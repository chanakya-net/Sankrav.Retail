using Sankrav.Retail.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Infrastructure.Account;

internal sealed class AccountEffects(ApplicationDbContext db, AccountState state, TimeProvider clock)
{
    private Task<AccountLink?> FindAsync(string subject, CancellationToken ct) =>
        db.Set<AccountLink>().AsNoTracking().SingleOrDefaultAsync(l => l.Subject == subject && l.Issuer == state.Issuer, ct);

    internal async Task RevokeAsync(string subject, string? sid, CancellationToken ct)
    {
        if (await FindAsync(subject, ct) is { } link)
        {
            await state.RevokeAsync(link, sid, null, clock.GetUtcNow(), ct);
        }
    }

    // Raw SQL reason: Reserve review cases without duplicates and advance profile versions monotonically.
    internal async Task ApplyAsync(LifecycleEvent item, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var payload = EventPayloads.Read(item);
        if (payload is SessionRevokedPayload session)
        {
            await state.RememberAsync(item.Sub, session.Sid, now, ct);
            await RevokeAsync(item.Sub, session.Sid, ct);
            return;
        }

        if (payload is DeletionReviewPayload review)
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO account_reviews(issuer,subject,case_id,created)
                VALUES({state.Issuer},{item.Sub},{review.CaseId},{now}) ON CONFLICT DO NOTHING
                """, ct);
            return;
        }

        if (await FindAsync(item.Sub, ct) is not { } link)
        {
            return;
        }

        switch (payload)
        {
            case RevisionPayload revision:
                await RevisionAsync(link, item.Type, revision.Revision, item.Position, ct);
                break;
            case ContactVersionPayload contact:
                await ContactAsync(link, contact.ContactVersion, ct);
                break;
            case ProfileVersionPayload profile:
                await db.Database.ExecuteSqlAsync($"""
                    UPDATE account_links SET profile_version=greatest(profile_version,{profile.ProfileVersion}) WHERE id={link.Id}
                    """, ct);
                break;
        }
    }

    internal async Task ReconcileAsync(Change change, CancellationToken ct)
    {
        if (change.RevokedSid is { } sid)
        {
            await state.RememberAsync(change.Sub, sid, clock.GetUtcNow(), ct);
            await RevokeAsync(change.Sub, sid, ct);
        }

        if (await FindAsync(change.Sub, ct) is { } link)
        {
            await RevisionAsync(link, change.Active ? "AccountEnabled" : "AccountDisabled", change.Revision, change.Position, ct);
            await ContactAsync(link, change.ContactVersion, ct);
        }
    }

    // Raw SQL reason: Couple a newer contact version to invalidation of the verified email in one writable CTE.
    private async Task ContactAsync(AccountLink link, long version, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"""
            WITH changed AS (
              UPDATE account_links SET contact_version={version}
              WHERE id={link.Id} AND contact_version<{version} RETURNING user_id
            ) UPDATE users SET is_email_verified=false, security_version=security_version+1 WHERE id IN (SELECT user_id FROM changed)
            """, ct);
    }

    // Raw SQL reason: Raise the revision floor and apply account restrictions atomically across event replays.
    private async Task RevisionAsync(AccountLink link, string kind, long revision, long position, CancellationToken ct)
    {
        var disabled = kind is "AccountDisabled" or "AccountClosed";
        if (kind == "AccountClosed")
        {
            await db.Database.ExecuteSqlAsync($"UPDATE account_links SET retired=true WHERE id={link.Id}", ct);
        }

        // Restrictive events may have been applied ahead of an earlier enable. Only account
        // state events compete for the block cursor. A security revision is a separate floor.
        var changesBlock = disabled || kind == "AccountEnabled";
        await db.Database.ExecuteSqlAsync($"""
            UPDATE users SET minimum_revision=greatest(minimum_revision,{revision}),
                centrally_blocked=CASE WHEN {changesBlock} AND block_position<={position}
                    THEN {disabled} ELSE centrally_blocked END,
                block_position=CASE WHEN {changesBlock} THEN greatest(block_position,{position}) ELSE block_position END
            WHERE id={link.UserId}
            """, ct);
        await state.RevokeAsync(link, null, disabled ? null : revision, clock.GetUtcNow(), ct);
    }
}
