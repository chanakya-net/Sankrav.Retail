using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Services.Auth;

/// <summary>
/// What every protected request is checked against. A token proves only that this server signed it;
/// whether it still means anything is decided here, against the live session, account and
/// membership.
/// </summary>
internal sealed class LiveSessionValidator(
    ApplicationDbContext db,
    IRecoveryEpochProvider recoveryEpochs,
    TimeProvider clock,
    Account.SessionEvidence evidence) : ILiveSessionAuthority
{
    public async Task<bool> IsValidAsync(SessionClaims claims, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(claims);

        var now = clock.GetUtcNow();
        var epoch = await recoveryEpochs.GetCurrentAsync(cancellationToken);

        // Judge the device, user and membership in one PostgreSQL statement. In addition to
        // avoiding round trips during transport handoffs, all three facts use the same snapshot.
        var sessions = evidence.Valid(now).Where(item => item.Session.Id == claims.SessionId &&
            item.Session.UserId == claims.UserId && item.Session.SecurityVersion == claims.SecurityVersion &&
            item.Session.RecoveryEpoch == epoch && item.Session.ActiveShopId == claims.ActiveShopId);

        // Scope version is deliberately omitted. Multiple valid tokens for the device's current
        // shop remain usable, while a token for a previously active shop fails the check above.
        if (claims.ActiveShopId is { } shopId)
        {
            if (!Enum.TryParse<ShopRole>(claims.ActiveShopRole, ignoreCase: true, out var role))
            {
                return false;
            }

            sessions = sessions.Where(item => (role != ShopRole.Owner || item.Session.StrongProof)
                && db.ShopMemberships.Any(membership =>
                membership.UserId == item.Session.UserId && membership.ShopId == shopId &&
                membership.Status == MembershipStatus.Active && membership.Role == role));
        }

        var current = await sessions.SingleOrDefaultAsync(cancellationToken);
        if (current is null)
        {
            return false;
        }

        // Transactional callers revalidate local authority. The network check belongs before any locks.
        if (db.Database.CurrentTransaction != null)
        {
            return current.Session.StatusVerifiedAt > now.AddMinutes(-5);
        }

        if (!await evidence.CheckAsync(current, cancellationToken))
        {
            return false;
        }

        // A coalesced provider check is shared by several local sessions. Re-evaluate this
        // caller's own session and role after the network wait, including concurrent revocations.
        return (!current.Uncertain && current.Session.StatusVerifiedAt > now.AddMinutes(-5))
            || await sessions.AnyAsync(cancellationToken);
    }

    public Task<bool> HasStrongProofAsync(SessionClaims claims, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(claims);

        return db.AuthSessions.AsNoTracking().AnyAsync(
            session => session.Id == claims.SessionId && session.UserId == claims.UserId && session.StrongProof,
            cancellationToken);
    }
}
