using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Infrastructure.Account;

/// <summary>Claim work under shop RLS, call Account outside locks, then apply only the reply to that claim.</summary>
internal sealed class InvitationDelivery(
    ApplicationDbContext db,
    Sankrav.Retail.Application.Common.Interfaces.ITenantWriteScope tenant,
    IInvitationClient client,
    TimeProvider clock)
{
    private sealed record Candidate(Guid ShopId, Guid Id);

    public async Task RunAsync(CancellationToken ct)
    {
        foreach (var key in await ScanAsync(ct))
        {
            var item = await ClaimAsync(key, ct);
            if (item is not null)
            {
                await DeliverAsync(item, ct);
            }
        }
    }

    // The read-only scan policy exposes due rows. Personal data is loaded only after binding a shop.
    private async Task<List<Candidate>> ScanAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var keys = await db.ShopInvitations.AsNoTracking()
            .Where(i => i.NextAttempt <= now)
            .OrderBy(i => i.NextAttempt).ThenBy(i => i.Id)
            .Select(i => new Candidate(i.ShopId, i.Id))
            .Take(16).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return keys;
    }

    private async Task<ShopInvitation?> ClaimAsync(Candidate key, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await tenant.EnterAsync(key.ShopId, ct);
        var query = db.ShopInvitations.Where(i => i.Id == key.Id && i.ShopId == key.ShopId);
        var count = await query.Where(i => i.NextAttempt <= now && i.AcceptedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.NextAttempt, now.AddMinutes(2))
                .SetProperty(i => i.Attempts, i => i.Attempts + 1), ct);
        var item = count == 1 ? await query.AsNoTracking().SingleAsync(ct) : null;
        await tx.CommitAsync(ct);
        return item;
    }

    private async Task DeliverAsync(ShopInvitation item, CancellationToken ct)
    {
        if (item.RevokedAt is null && item.ExpiresAt <= clock.GetUtcNow())
        {
            await FinishAsync(item, null, null, ct);
            return;
        }

        InvitationStatus status;
        try
        {
            status = await SendAsync(item, ct);
        }
        catch (IdentityClientException ex) when (ProviderCall.Permanent(ex))
        {
            await FinishAsync(item, null, null, ct);
            return;
        }
        catch (Exception ex) when (ProviderCall.Transient(ex) && !ct.IsCancellationRequested)
        {
            // A lost registration reply may already have sent mail. Retry the identical version and expiry.
            var due = Retry.Next(clock.GetUtcNow(), item.Attempts - 1, ex);
            await FinishAsync(item, null, due, ct);
            return;
        }

        DateTimeOffset? poll = status.Delivery == "Queued" ? clock.GetUtcNow().AddSeconds(30) : null;
        await FinishAsync(item, status, poll, ct);
    }

    private Task<InvitationStatus> SendAsync(ShopInvitation item, CancellationToken ct)
    {
        var offer = new InvitationReference(item.Id, item.Version, item.ShopId.ToString("D"));
        if (item.ChallengeId is Guid challenge)
        {
            var lookup = new InvitationLookup(offer, challenge);
            return item.RevokedAt.HasValue ? client.CancelAsync(lookup, ct) : client.StatusAsync(lookup, ct);
        }

        return item.RevokedAt.HasValue
            ? client.CancelOfferAsync(offer, ct)
            : client.RegisterAsync(new RegisterInvitation(offer, item.Email, item.ExpiresAt, "join"), ct);
    }

    private async Task FinishAsync(ShopInvitation item, InvitationStatus? reply, DateTimeOffset? due, CancellationToken ct)
    {
        var state = reply?.Delivery ?? (due.HasValue ? item.DeliveryState : "Failed");
        var challenge = reply?.ChallengeId ?? item.ChallengeId;
        var masked = reply?.MaskedEmail ?? item.MaskedEmail;
        var attempts = reply is null ? item.Attempts : 0;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await tenant.EnterAsync(item.ShopId, ct);
        // Withdrawal resets attempts and makes cancellation due immediately. A stale reply must never undo it.
        var updated = await db.ShopInvitations.Where(i => i.Id == item.Id && i.ShopId == item.ShopId && i.Version == item.Version
                && i.AcceptedAt == null && i.RevokedAt == item.RevokedAt && i.NextAttempt == item.NextAttempt
                && i.Attempts == item.Attempts)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.NextAttempt, due)
                .SetProperty(i => i.ChallengeId, challenge)
                .SetProperty(i => i.MaskedEmail, masked)
                .SetProperty(i => i.DeliveryState, state)
                .SetProperty(i => i.Attempts, attempts), ct);
        await tx.CommitAsync(ct);
        if (updated == 1 && state == "Failed")
        {
            AccountMetrics.FailedInvitations.Add(1);
        }
    }
}
