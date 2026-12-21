using Sankrav.Retail.Domain.Entities;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Identity.AspNetCore;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Infrastructure.Account;

internal sealed class AccountInbox(
    ApplicationDbContext db, AccountState state, AccountEffects effects, TimeProvider clock) : IIdentityInbox
{
    public async Task<bool> CommitAsync(Delivery delivery, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var stream = await state.LockAsync(null, ct);
        if (delivery.Iss != stream.Issuer || stream.Quarantined)
        {
            return false;
        }

        var events = delivery.Events.OrderBy(e => e.Position).ToArray();
        var payloads = events.Select(e => JsonSerializer.Serialize(e, ContractJson.Default.LifecycleEvent)).ToArray();
        var hashes = payloads.Select(AccountTokens.HashToken).ToArray();
        var ids = events.Select(e => e.Id).ToArray();
        var positions = events.Select(e => e.Position).ToArray();
        var now = clock.GetUtcNow();
        // Raw SQL reason: insert a validated batch in one statement and identify replays under both unique keys.
        var inserted = await db.Database.SqlQuery<string>($"""
            INSERT INTO account_event_inbox(issuer,event_id,position,digest,payload,received)
            SELECT {stream.Issuer},id,pos,hash,body,{now}
            FROM unnest({ids},{positions},{hashes},{payloads}) AS batch(id,pos,hash,body)
            ON CONFLICT DO NOTHING RETURNING event_id AS "Value"
            """).ToListAsync(ct);
        for (var i = 0; i < events.Length; i++)
        {
            if (inserted.Remove(ids[i]))
            {
                AccountMetrics.Lag.Record(Math.Max(0, now.ToUnixTimeSeconds() - events[i].OccurredAt));
                await ApplyEarlyAsync(stream, events[i], ct);
            }
            else if (!await MatchesStoredAsync(events[i], hashes[i], ct))
            {
                await tx.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                return await QuarantineAsync(ct);
            }
        }

        await DrainAsync(stream, ct);
        await tx.CommitAsync(ct);
        return true;
    }

    // Raw SQL reason: Match both unique keys before comparing signed payloads for a replay.
    private async Task<bool> MatchesStoredAsync(LifecycleEvent item, string hash, CancellationToken ct)
    {
        // A library upgrade may change escaping or property order. Compare the signed facts on a digest mismatch.
        var previous = await db.Database.SqlQuery<string>($"""
            SELECT CASE WHEN digest={hash} THEN '' ELSE payload END AS "Value" FROM account_event_inbox
              WHERE issuer={state.Issuer} AND event_id={item.Id} AND position={item.Position}
            """).SingleOrDefaultAsync(ct);
        return previous is not null && (previous.Length == 0 || Equivalent(item, previous));
    }

    private async Task ApplyEarlyAsync(AccountCursor stream, LifecycleEvent item, CancellationToken ct)
    {
        if (item.Position <= stream.Position)
        {
            // A snapshot already reconciled this position. Keep review and retirement facts it cannot express.
            if (item.Type is "DeletionReviewRequested" or "AccountClosed" or "SessionRevoked" or "ProfileChanged")
            {
                await effects.ApplyAsync(item, ct);
            }

            await MarkAsync(item, ct);
        }
        else if (item.Position > stream.Position + 1 && item.Type is "SessionRevoked" or "AccountClosed"
            or "AccountDisabled" or "SecurityRevisionChanged")
        {
            // A gap must never delay a restrictive change. All these effects are monotonic and idempotent.
            await effects.ApplyAsync(item, ct);
        }
    }

    private static bool Equivalent(LifecycleEvent item, string stored)
    {
        var prior = JsonSerializer.Deserialize(stored, ContractJson.Default.LifecycleEvent);
        return prior is not null && prior.Position == item.Position && prior.Id == item.Id && prior.Sub == item.Sub
            && prior.Type == item.Type && prior.OccurredAt == item.OccurredAt && prior.PayloadVersion == item.PayloadVersion
            && JsonElement.DeepEquals(prior.Payload, item.Payload);
    }

    // Raw SQL reason: Read unapplied event payloads in stream order without materializing the entire inbox.
    private async Task DrainAsync(AccountCursor stream, CancellationToken ct)
    {
        var pending = await db.Database.SqlQuery<string>($"""
            SELECT payload AS "Value" FROM account_event_inbox WHERE issuer={stream.Issuer}
              AND position>{stream.Position} ORDER BY position LIMIT 101
            """).ToListAsync(ct);
        var count = 0;
        foreach (var text in pending.Take(100))
        {
            var item = JsonSerializer.Deserialize(text, ContractJson.Default.LifecycleEvent)!;
            if (item.Position != stream.Position + 1)
            {
                break;
            }

            await effects.ApplyAsync(item, ct);
            await MarkAsync(item, ct);
            stream.Position = item.Position;
            count++;
        }

        var wasUncertain = stream.Uncertain;
        stream.Uncertain = count != pending.Count;
        if (!wasUncertain && stream.Uncertain && count < 100)
        {
            AccountMetrics.Gaps.Add(1);
        }

        await db.SaveChangesAsync(ct);
    }

    // Raw SQL reason: Mark one event applied under the stream lock in the effects transaction.
    private Task<int> MarkAsync(LifecycleEvent item, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            UPDATE account_event_inbox SET applied={clock.GetUtcNow()} WHERE issuer={state.Issuer} AND event_id={item.Id}
            """, ct);

    // Raw SQL reason: Upsert quarantine even if a conflicting first delivery rolled back stream creation.
    private async Task<bool> QuarantineAsync(CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_streams(issuer,position,uncertain,quarantined) VALUES({state.Issuer},0,true,true)
            ON CONFLICT(issuer) DO UPDATE SET uncertain=true,quarantined=true
            """, ct);
        AccountMetrics.Quarantine.Add(1);
        return false;
    }

    // Account omits delivery of a sign-out to its origin but reserves its stream position.
    // Reconcile one short page before new business authority, without waiting for the next worker tick.
    internal async Task<bool> ReadyForGrantAsync(IProductIdentityClient client, CancellationToken ct)
    {
        var prior = await db.Set<AccountCursor>().AsNoTracking().SingleOrDefaultAsync(e => e.Issuer == state.Issuer, ct);
        if (prior is null || !prior.Uncertain || prior.Quarantined)
        {
            return prior?.Quarantined != true;
        }

        try
        {
            var page = await client.ReadSnapshotAsync(new SnapshotRequest(prior.Position, 32), ct);
            await ReconcilePageAsync(prior, page, quarantineOnMissingHistory: false, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && (ProviderCall.Transient(ex) || ProviderCall.Permanent(ex)))
        {
            return false;
        }

        // Another replica may have advanced the cursor while the snapshot was in flight.
        return !await db.Set<AccountCursor>().AnyAsync(s => s.Issuer == state.Issuer && (s.Uncertain || s.Quarantined), ct);
    }

    internal async Task RepairAsync(IProductIdentityClient client, CancellationToken ct)
    {
        for (var page = 0; page < 3; page++)
        {
            db.ChangeTracker.Clear();
            if (!await RepairPageAsync(client, ct))
            {
                break;
            }
        }
    }

    private async Task<bool> RepairPageAsync(IProductIdentityClient client, CancellationToken ct)
    {
        var prior = await db.Set<AccountCursor>().AsNoTracking().SingleOrDefaultAsync(e => e.Issuer == state.Issuer, ct);
        if (prior is { Quarantined: true })
        {
            await RevokeQuarantineAsync(ct);
            return false;
        }

        if (prior is not { Uncertain: true })
        {
            return false;
        }

        var page = await client.ReadSnapshotAsync(new SnapshotRequest(prior.Position, 500), ct);
        return await ReconcilePageAsync(prior, page, quarantineOnMissingHistory: true, ct);
    }

    // Raw SQL reason: Fetch the original signed inbox payload for this exact snapshot position.
    private async Task<bool> ReconcilePageAsync(
        AccountCursor prior,
        Snapshot page,
        bool quarantineOnMissingHistory,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var stream = await state.LockAsync(null, ct);
        if (stream.Position != prior.Position || stream.Quarantined)
        {
            return false;
        }

        await DrainAsync(stream, ct);
        foreach (var change in page.Items)
        {
            if (!stream.Uncertain || change.Position <= stream.Position)
            {
                continue;
            }

            if (change.Position != stream.Position + 1)
            {
                break;
            }

            var stored = await db.Database.SqlQuery<string>($"""
                SELECT payload AS "Value" FROM account_event_inbox WHERE issuer={state.Issuer} AND position={change.Position}
                """).SingleOrDefaultAsync(ct);
            if (stored is not null)
            {
                var item = JsonSerializer.Deserialize(stored, ContractJson.Default.LifecycleEvent)!;
                await effects.ApplyAsync(item, ct);
                await MarkAsync(item, ct);
            }
            else
            {
                await effects.ReconcileAsync(change, ct);
            }

            stream.Position = change.Position;
        }

        await DrainAsync(stream, ct);
        if (quarantineOnMissingHistory && stream.Uncertain && stream.Position == prior.Position)
        {
            // The provider returned no usable history. The missing subjects are unknown. Block all
            // sessions for the issuer immediately and sweep their rows in bounded groups.
            stream.Quarantined = true;
            AccountMetrics.Quarantine.Add(1);
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return stream.Uncertain;
    }

    // Raw SQL reason: Page affected links from the persisted sweep cursor and advance it in the same transaction.
    private async Task RevokeQuarantineAsync(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var stream = await state.LockAsync(null, ct);
        if (!stream.Quarantined)
        {
            return;
        }

        var links = await db.Set<AccountLink>().FromSql($"""
            SELECT l.* FROM account_links l JOIN account_streams s ON l.issuer=s.issuer
              WHERE l.issuer={state.Issuer} AND (s.revoked_through IS NULL OR l.id>s.revoked_through)
              ORDER BY l.id LIMIT 32
            """).AsNoTracking().ToListAsync(ct);
        foreach (var link in links)
        {
            await state.RevokeAsync(link, null, null, clock.GetUtcNow(), ct);
        }

        if (links.Count > 0)
        {
            await db.Database.ExecuteSqlAsync($"""
                UPDATE account_streams SET revoked_through={links[^1].Id} WHERE issuer={state.Issuer}
                """, ct);
        }

        await tx.CommitAsync(ct);
    }

    // Raw SQL reason: Deduplicate logout notices by issuer and ID and resolve their original session binding.
    public async Task<bool> LogoutAsync(Logout logout, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var stream = await state.LockAsync(null, ct);
        if (logout.Iss != stream.Issuer || (logout.Sid is null && logout.Sub is null))
        {
            return false;
        }

        var hash = AccountTokens.HashToken(JsonSerializer.Serialize(new { logout.Sub, logout.Sid }));
        var inserted = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_logout_inbox VALUES({stream.Issuer},{logout.Jti},{hash},{clock.GetUtcNow()})
            ON CONFLICT DO NOTHING
            """, ct);
        if (inserted == 0)
        {
            return await db.Database.SqlQuery<bool>($"""
                SELECT EXISTS(SELECT FROM account_logout_inbox WHERE issuer={stream.Issuer}
                  AND notice={logout.Jti} AND digest={hash}) AS "Value"
                """).SingleAsync(ct);
        }

        var subject = logout.Sub;
        if (logout.Sid is { } sid)
        {
            await state.RememberAsync(subject ?? "", sid, clock.GetUtcNow(), ct);
            subject ??= await db.Database.SqlQuery<string>($"""
                SELECT subject AS "Value" FROM account_bindings WHERE issuer={stream.Issuer} AND sid={sid}
                """).SingleOrDefaultAsync(ct);
        }

        if (subject is not null)
        {
            await effects.RevokeAsync(subject, logout.Sid, ct);
        }

        await tx.CommitAsync(ct);
        return true;
    }
}
