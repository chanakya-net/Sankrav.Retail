using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Identity.Client;

namespace Sankrav.Retail.Infrastructure.Account;

// Orders mutations against event application. Session changes take a shared stream lock then a per-person lock.
// Receivers take the exclusive stream lock. Neither path holds database locks over a network call.
internal sealed class AccountState(
    ApplicationDbContext db, IOptions<IdentityClientOptions> options, AccountSettings settings,
    IProductIdentityClient client, TimeProvider clock)
{

    internal string Issuer => options.Value.Issuer;

    // Raw SQL reason: Initialize the issuer cursor idempotently and serialize first admission with a transaction advisory lock.
    internal async Task<AccountCursor> LockAsync(string? subject, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db.Database.CurrentTransaction);
        var stream = db.Set<AccountCursor>().Where(x => x.Issuer == Issuer);
        if (subject is null)
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO account_streams(issuer,position,uncertain,quarantined)
                VALUES({Issuer},0,false,false) ON CONFLICT DO NOTHING
                """, ct);
            return (await stream.ForUpdate().SingleOrDefaultAsync(ct))!;
        }

        var shared = await stream.AsNoTracking().ForShare().SingleOrDefaultAsync(ct);
        if (shared is null)
        {
            shared = await LockAsync(null, ct);
        }

        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({subject}, 1103))", ct);
        return shared;
    }

    // Raw SQL reason: Check both subject-specific and session-wide tombstones with a single existence query.
    internal Task<bool> BlockedAsync(string subject, string sid, CancellationToken ct) =>
        db.Database.SqlQuery<bool>($"""
            SELECT EXISTS(SELECT FROM account_tombstones WHERE issuer={Issuer} AND subject IN ('',{subject})
                AND sid={sid}) AS "Value"
            """).SingleAsync(ct);

    // Raw SQL reason: Invalidate matching live sessions in one statement under the account transaction.
    internal async Task RevokeAsync(
        AccountLink link,
        string? sid,
        long? below,
        DateTimeOffset now,
        CancellationToken ct,
        Guid? exceptSession = null)
    {
        await db.Database.ExecuteSqlAsync($"""
            UPDATE auth_sessions SET revoked_at={now}, revocation_reason='central'
            WHERE account_link_id={link.Id} AND revoked_at IS NULL
              AND ({sid}::text IS NULL OR provider_sid={sid})
              AND ({exceptSession}::uuid IS NULL OR id<>{exceptSession})
              AND ({below}::bigint IS NULL OR provider_revision<{below})
            """, ct);
    }

    // Raw SQL reason: Preserve revocation across replay through an idempotent tombstone upsert.
    internal Task RememberAsync(string subject, string sid, DateTimeOffset now, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_tombstones VALUES({Issuer},{subject},{sid},{now.AddDays(settings.RetentionDays)})
            ON CONFLICT(issuer,subject,sid) DO UPDATE SET retain_until=greatest(account_tombstones.retain_until,excluded.retain_until)
            """, ct);

    // Raw SQL reason: Enqueue each central session exactly once using its unique termination key.
    internal async Task<bool> SignOutAsync(AccountLink link, string sid, DateTimeOffset now, CancellationToken ct)
    {
        await RememberAsync(link.Subject, sid, now, ct);
        // Reserve the first delivery for this request. A crash leaves durable work for the worker.
        return await db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_terminations(issuer,subject,sid,due) VALUES({Issuer},{link.Subject},{sid},{now.AddSeconds(10)})
            ON CONFLICT DO NOTHING
            """, ct) == 1;
    }

    // Finish the prior central session before rendering the next Account MFA form. Otherwise
    // revocation mid-form can invalidate the provider's antiforgery cookie. No locks cross this call.
    internal async Task DeliverAfterCommitAsync(string subject, string sid, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(4));
        var pending = new Termination(Issuer, subject, sid, 0);
        try
        {
            await pending.SendAsync(db, client, clock, timeout.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            // The worker retries the same binding. Never roll back local sign-out.
        }
    }
}
