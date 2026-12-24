using Sankrav.Retail.Application.Features.Auth.Account;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Infrastructure.Account;

internal static class AccountMetrics
{
    internal const string Name = "Sankrav.Retail.Account";
    internal static readonly Meter Meter = new(Name);
    internal static readonly Counter<long> Quarantine = Meter.CreateCounter<long>("retail.account.quarantines");
    internal static readonly Counter<long> FailedInvitations = Meter.CreateCounter<long>("retail.account.invitations.failed");
    internal static readonly Counter<long> Stale = Meter.CreateCounter<long>("retail.account.stale");
    internal static readonly Histogram<double> Lag = Meter.CreateHistogram<double>("retail.account.event.lag", "s");
    internal static readonly Counter<long> Outcomes = Meter.CreateCounter<long>("retail.identity.outcomes");
    internal static readonly Histogram<double> Status = Meter.CreateHistogram<double>("retail.identity.status.duration", "ms");
    internal static readonly Histogram<long> Pending = Meter.CreateHistogram<long>("retail.identity.pending");
    internal static readonly Counter<long> Gaps = Meter.CreateCounter<long>("retail.identity.gaps");
}

internal sealed class AccountUnavailableException : Exception;

internal sealed class Evidence
{
    public required AuthSession Session { get; init; }
    public required AccountLink Link { get; init; }
    public bool Uncertain { get; init; }
}
internal static class ProviderCall
{
    internal static bool Transient(Exception ex) =>
        ex is IdentityClientException { StatusCode: null or 408 or 429 or >= 500 }
            or IOException or TimeoutException or HttpRequestException or OperationCanceledException;

    internal static bool Permanent(Exception ex) => ex is IdentityClientException && !Transient(ex);

    /// <summary>Account turned away the call itself, as when this service's credential or registration is not accepted.</summary>
    internal static bool Refused(Exception ex) => ex is IdentityClientException { StatusCode: 401 or 403 };

    internal static async Task<Confirmation?> CheckAsync(
        IProductIdentityClient client, Binding binding, long revision, TimeProvider clock, CancellationToken ct)
    {
        var start = Stopwatch.GetTimestamp();
        try
        {
            var response = await client.CheckAsync(new StatusRequest([binding]), ct);
            var now = clock.GetUtcNow();
            if (response?.Items is not [{ } item] || response.EvaluatedAtUtc <= now.AddSeconds(-300)
                || response.EvaluatedAtUtc > now.AddMinutes(1)
                || (item.Active && (item.ContactVersion == null || item.Revision == null
                    || item.ExpiresAt == null || item.ExpiresAt > DateTimeOffset.MaxValue.ToUnixTimeSeconds())))
            {
                throw new AccountUnavailableException();
            }

            if (!item.Active || item.Revision != revision || item.ExpiresAt is not { } expiry || expiry <= now.ToUnixTimeSeconds())
            {
                return null;
            }

            var verified = response.EvaluatedAtUtc > now ? now : response.EvaluatedAtUtc;
            return new Confirmation(verified, DateTimeOffset.FromUnixTimeSeconds(expiry), item.ContactVersion!.Value);
        }
        catch (Exception ex) when ((Transient(ex) || Permanent(ex)) && !ct.IsCancellationRequested)
        {
            throw new AccountUnavailableException();
        }
        finally
        {
            AccountMetrics.Status.Record(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
    }
}

// The task owns a scope independent of the first caller. Disconnecting one waiter never cancels the others.
internal sealed class StatusGate(IServiceScopeFactory scopes, TimeProvider clock)
{
    private readonly ConcurrentDictionary<(Guid, string, long), Lazy<Task<bool>>> _checks = new();

    internal async Task<bool> VerifyAsync(Evidence evidence, CancellationToken ct)
    {
        var session = evidence.Session;
        var now = clock.GetUtcNow();
        if (session.ProviderExpiresAt <= now)
        {
            return false;
        }

        if (!evidence.Uncertain && session.StatusVerifiedAt > now.AddSeconds(-300))
        {
            return true;
        }

        AccountMetrics.Stale.Add(1);
        var key = (evidence.Link.Id, session.ProviderSid, session.ProviderRevision);
        var pending = _checks.GetOrAdd(key, _ => new Lazy<Task<bool>>(async () =>
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                return await scope.ServiceProvider.GetRequiredService<EvidenceWriter>().CheckAsync(evidence, timeout.Token);
            }
            catch (OperationCanceledException)
            {
                throw new AccountUnavailableException();
            }
            finally
            {
                _checks.TryRemove(key, out var removed);
            }
        }));
        return await pending.Value.WaitAsync(ct);
    }
}

internal sealed class EvidenceWriter(ApplicationDbContext db, AccountState state, IProductIdentityClient client, TimeProvider clock)
{
    // Raw SQL reason: Advance verified time monotonically without reviving revoked or expired provider sessions.
    internal async Task<bool> CheckAsync(Evidence evidence, CancellationToken ct)
    {
        var session = evidence.Session;
        var link = evidence.Link;
        var sid = session.ProviderSid;
        // An older read can reach the gate just after another waiter committed and removed its task.
        // Consult the committed evidence before starting another provider call on that stale path.
        if (!evidence.Uncertain && await AlreadyVerifiedAsync(session, ct))
        {
            return true;
        }

        var status = await ProviderCall.CheckAsync(client, new Binding(link.Subject, sid), session.ProviderRevision, clock, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var stream = await state.LockAsync(link.Subject, ct);
        if (stream.Quarantined || await state.BlockedAsync(link.Subject, sid, ct))
        {
            return false;
        }
        if (status is null)
        {
            var now = clock.GetUtcNow();
            await state.RevokeAsync(link, sid, null, now, ct);
            await state.RememberAsync(link.Subject, sid, now, ct);
            await tx.CommitAsync(ct);
            return false;
        }

        if (status.ContactVersion > link.ContactVersion)
        {
            await db.Users.Where(u => u.Id == link.UserId &&
                db.Set<AccountLink>().Any(l => l.Id == link.Id && l.ContactVersion < status.ContactVersion))
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsEmailVerified, false)
                    .SetProperty(u => u.SecurityVersion, u => u.SecurityVersion + 1), ct);
            await tx.CommitAsync(ct);
            return false;
        }

        var updated = await db.Database.ExecuteSqlAsync($"""
            UPDATE auth_sessions SET status_verified_at=greatest(status_verified_at,{status.Verified}),
              provider_expires_at=CASE WHEN status_verified_at <= {status.Verified} THEN {status.Expires} ELSE provider_expires_at END
            WHERE account_link_id={link.Id} AND provider_sid={sid} AND provider_revision={session.ProviderRevision}
              AND revoked_at IS NULL AND provider_expires_at>{clock.GetUtcNow()}
            """, ct);
        await tx.CommitAsync(ct);
        return updated > 0;
    }

    private async Task<bool> AlreadyVerifiedAsync(AuthSession session, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var threshold = clock.GetUtcNow().AddSeconds(-300);
        var confirmed = await db.AuthSessions.AsNoTracking().AnyAsync(s => s.Id == session.Id
            && s.StatusVerifiedAt > threshold && s.RevokedAt == null
            && !db.Set<AccountCursor>().Any(stream => stream.Issuer == state.Issuer && (stream.Uncertain || stream.Quarantined)), ct);
        await tx.CommitAsync(ct);
        return confirmed;
    }
}

internal sealed class SessionEvidence(ApplicationDbContext db, AccountState state, StatusGate gate)
{
    internal IQueryable<Evidence> Valid(DateTimeOffset now) =>
        from s in db.AuthSessions.AsNoTracking()
        join u in db.Users.AsNoTracking() on s.UserId equals u.Id
        join l in db.Set<AccountLink>().AsNoTracking() on s.AccountLinkId equals l.Id
        where !db.Set<AccountCursor>().Any(stream => stream.Issuer == l.Issuer && stream.Quarantined)
            && l.Issuer == state.Issuer && !l.Retired && l.UserId == u.Id && !u.CentrallyBlocked
            && s.ProviderRevision >= u.MinimumRevision && s.ProviderExpiresAt > now
            && u.IsLoginEnabled && u.IsEmailVerified && u.Email != null && s.SecurityVersion == u.SecurityVersion
            && s.ExpiresAt > now && s.RevokedAt == null
            && !db.Set<AccountTombstone>().Any(t => t.Issuer == l.Issuer && t.Sid == s.ProviderSid
                && (t.Subject == "" || t.Subject == l.Subject))
        select new Evidence
        {
            Session = s,
            Link = l,
            Uncertain = db.Set<AccountCursor>().Any(e => e.Issuer == l.Issuer && (e.Uncertain || e.Quarantined)),
        };

    internal Task<bool> CheckAsync(Evidence evidence, CancellationToken ct) => gate.VerifyAsync(evidence, ct);
}
