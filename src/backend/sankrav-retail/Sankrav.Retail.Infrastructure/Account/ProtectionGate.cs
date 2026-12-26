using Sankrav.Retail.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Infrastructure.Account;


internal sealed class ProtectionGate(ApplicationDbContext db, IProductIdentityClient client, TimeProvider clock, AccountInbox inbox)
{
    private const string Link = "LinkEstablished";
    private const string Protection = "ProtectedBusinessHistoryEstablished";

    internal Task<bool> ReadyAsync(CancellationToken ct) => inbox.ReadyForGrantAsync(client, ct);

    internal Task QueueLinkAsync(Guid id, CancellationToken ct) => QueueAsync(id, Link, ct);

    // Raw SQL reason: Reserve one stable signal per link and kind despite concurrent protection attempts.
    private Task<int> QueueAsync(Guid id, string kind, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_signals(link_id,kind,id,due) VALUES({id},{kind},{Guid.NewGuid()},{clock.GetUtcNow()})
            ON CONFLICT DO NOTHING
            """, ct);

    internal async Task<bool> EnsureAsync(AccountLink link, CancellationToken ct)
    {
        if (link.ProtectionAcknowledgedAt.HasValue)
        {
            return true;
        }

        if (await db.Set<AccountCursor>().AnyAsync(s => s.Issuer == link.Issuer && (s.Uncertain || s.Quarantined), ct))
        {
            return false;
        }

        if (link.LinkAcknowledgedAt is null && !await EnsureSignalAsync(link.Id, Link, ct))
        {
            return false;
        }

        await QueueAsync(link.Id, Protection, ct);
        return await EnsureSignalAsync(link.Id, Protection, ct);
    }

    private async Task<bool> EnsureSignalAsync(Guid id, string kind, CancellationToken ct)
    {
        var item = await Query().SingleAsync(i => i.Link == id && i.Kind == kind, ct);
        if (item.Due is null && !item.Failed)
        {
            return true;
        }

        // Explicit business actions may retry immediately, except during a provider throttle. That includes a
        // failed signal: its row does not say why it failed, and the provider answers a repeated id the same way.
        return item.BackgroundAttempts < 12 && !(item.RetryAfter > clock.GetUtcNow()) && await SendAsync(item, Attempt.Interactive, ct);
    }

    internal async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var due = await Query().Where(s => s.Due <= now).OrderBy(s => s.Due).Take(16).ToListAsync(ct);
        foreach (var item in due)
        {
            await SendAsync(item, Attempt.Background, ct);
        }
    }

    private sealed record Work(
        Guid Id,
        Guid Link,
        string Subject,
        string Kind,
        int Attempts,
        int BackgroundAttempts,
        DateTimeOffset? Due,
        DateTimeOffset? RetryAfter,
        bool Failed,
        bool Retired);

    // Raw SQL reason: Join pending signal receipts to stable subjects without mapping a mutable work entity.
    private IQueryable<Work> Query() => db.Database.SqlQuery<Work>($"""
        SELECT s.id AS id, s.link_id AS link, l.subject AS subject, s.kind AS kind, s.attempts,s.due,s.retry_after,s.failed,
               s.background_attempts,
               l.retired AS retired
        FROM account_signals s JOIN account_links l ON s.link_id=l.id
        """);

    private enum Attempt { Interactive, Background }

    // Raw SQL reason: Couple signal acknowledgement to its link update and preserve later retry deadlines.
    private async Task<bool> SendAsync(Work item, Attempt source, CancellationToken ct)
    {
        try
        {
            var signal = new Signal(item.Id.ToString("D"), item.Subject, item.Kind);
            var receipt = await client.SignalAsync(signal, ct);
            if (!receipt.Committed || receipt.Id != signal.Id)
            {
                throw new IdentityClientException("missing_receipt");
            }

            var now = clock.GetUtcNow();
            await db.Database.ExecuteSqlAsync($"""
                WITH sent AS (UPDATE account_signals SET due=NULL,retry_after=NULL,failed=false
                  WHERE id={item.Id} RETURNING link_id,kind)
                UPDATE account_links SET link_acknowledged_at=coalesce(link_acknowledged_at,{now})
                  FROM sent WHERE account_links.id=sent.link_id AND sent.kind={Link}
                """, ct);
            return true;
        }
        catch (IdentityClientException ex) when (ProviderCall.Permanent(ex) && (item.Retired || !ProviderCall.Refused(ex)))
        {
            await db.Database.ExecuteSqlAsync($"""
                UPDATE account_signals SET attempts=attempts+1,due=NULL,failed=true WHERE id={item.Id} AND due IS NOT NULL
                """, ct);
            return false;
        }
        catch (Exception ex) when ((ProviderCall.Transient(ex) || ProviderCall.Refused(ex)) && !ct.IsCancellationRequested)
        {
            var background = source == Attempt.Background;
            var due = Retry.Next(clock.GetUtcNow(), item.BackgroundAttempts, ex).AddMilliseconds(Random.Shared.Next(250));
            DateTimeOffset? throttle = ex is IdentityClientException { RetryAfterSeconds: > 0 } ? due : null;
            await db.Database.ExecuteSqlAsync($"""
                UPDATE account_signals SET attempts=attempts+1, background_attempts=background_attempts+{background}::int,
                  failed={background} AND background_attempts>=11,
                  due=CASE WHEN {background} AND background_attempts>=11 THEN NULL
                           WHEN {background} OR due IS NULL THEN greatest({due},retry_after)
                           ELSE greatest(due,{throttle}::timestamptz) END,
                  retry_after=greatest({throttle}::timestamptz,retry_after)
                WHERE id={item.Id} AND background_attempts={item.BackgroundAttempts} AND background_attempts<12
                  AND (due IS NOT NULL OR failed)
                """, ct);
            return false;
        }
    }

    // Raw SQL reason: Record protection only if its durable signal is acknowledged and the stream remains current.
    internal async Task<bool> MarkAsync(Guid linkId, DateTimeOffset now, CancellationToken ct) =>
        await db.Database.ExecuteSqlAsync($"""
            UPDATE account_links l SET protection_acknowledged_at=coalesce(protection_acknowledged_at,{now})
            WHERE id={linkId} AND NOT retired AND link_acknowledged_at IS NOT NULL
              AND EXISTS(SELECT FROM account_signals WHERE link_id=l.id AND kind={Protection} AND due IS NULL AND NOT failed)
            """, ct) == 1;
}

internal static class Retry
{
    internal static DateTimeOffset Next(DateTimeOffset now, int attempts, Exception ex) =>
        now.AddSeconds(Math.Max(Math.Min(3600, 2 << Math.Min(11, attempts)),
            (ex as IdentityClientException)?.RetryAfterSeconds ?? 0));
}
