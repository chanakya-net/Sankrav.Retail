using Microsoft.EntityFrameworkCore;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;
using Sankrav.Retail.Application.Features.Auth.Account;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Infrastructure.Account;

internal sealed class AdmissionStore(
    ApplicationDbContext db,
    AccountState state,
    ProtectionGate protection,
    IProductIdentityClient client) : IAccountAdmissionStore
{
    public Task<AccountCursor> LockAsync(string subject, CancellationToken ct) => state.LockAsync(subject, ct);

    public Task<AccountLink?> FindAsync(string subject, CancellationToken ct) =>
        db.Set<AccountLink>().SingleOrDefaultAsync(l => l.Issuer == state.Issuer && l.Subject == subject, ct);

    public void Add(AccountLink link) => db.Add(link);

    public Task QueueLinkAsync(Guid id, CancellationToken ct) => protection.QueueLinkAsync(id, ct);

    // Raw SQL reason: Reserve the central session binding only if it does not conflict with an existing subject.
    public async Task<bool> BindAsync(IdentityResult account, CancellationToken ct)
    {
        if (await state.BlockedAsync(account.Sub, account.Sid, ct))
        {
            return false;
        }

        return await db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_bindings VALUES({state.Issuer},{account.Sid},{account.Sub})
            ON CONFLICT(issuer,sid) DO UPDATE SET subject=excluded.subject WHERE account_bindings.subject=excluded.subject
            """, ct) == 1;
    }

    // Raw SQL reason: Coalesce repeated email conflicts into one operator review record per subject.
    public Task RecordCollisionAsync(string subject, DateTimeOffset now, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_collisions VALUES({state.Issuer},{subject},{now})
            ON CONFLICT(issuer,subject) DO UPDATE SET observed_at=excluded.observed_at
            """, ct);

    // Raw SQL reason: Keep the accepted invitation audit unique across retried handoffs.
    public Task RecordJoinAsync(Guid invitation, Guid link, DateTimeOffset now, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_join_audit VALUES({invitation},{link},{now}) ON CONFLICT DO NOTHING
            """, ct);

    // The invitee may not exist locally yet. Stable IDs let retries repeat the protection
    // handshake without committing a user before the seat and authority checks succeed.
    public async Task<bool> ProtectJoinAsync(InvitationEvidence evidence, CancellationToken ct)
    {
        var lookup = evidence.Invitation;
        try
        {
            var link = new Signal(lookup.Offer.InvitationId.ToString("D"), evidence.Subject, "LinkEstablished");
            var history = new Signal(lookup.ChallengeId.ToString("D"), evidence.Subject, "ProtectedBusinessHistoryEstablished");
            var first = await client.SignalAsync(link, ct);
            if (!first.Committed || first.Id != link.Id)
            {
                return false;
            }

            var second = await client.SignalAsync(history, ct);
            return second.Committed && second.Id == history.Id;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && (ProviderCall.Transient(ex) || ProviderCall.Permanent(ex)))
        {
            return false;
        }
    }
}
