using ErrorOr;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using AuthErrors = Sankrav.Retail.Application.Common.Errors.Errors.Auth;
using ShopErrors = Sankrav.Retail.Application.Common.Errors.Errors.Shop;

namespace Sankrav.Retail.Application.Common.Security;

/// <summary>
/// Finds the actor's membership of a shop among the memberships loaded with the user. Callers keep
/// their own role checks; only the user and membership lookups and their refusals are shared.
/// </summary>
internal static class ShopMembershipLookup
{
    internal static async Task<ErrorOr<ShopMembership>> FindShopMembershipAsync(
        this IUserRepository userRepository,
        Guid userId,
        Guid shopId,
        CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdWithDetailsAsync(userId, cancellationToken);
        if (user is null)
        {
            return AuthErrors.UserNotFound;
        }

        var membership = user.ShopMemberships.FirstOrDefault(sm => sm.ShopId == shopId);
        if (membership is null)
        {
            return ShopErrors.MembershipNotFound;
        }

        return membership;
    }

    internal static async Task<ErrorOr<ShopMembership>> FindActiveShopMembershipAsync(
        this IUserRepository userRepository,
        Guid userId,
        Guid shopId,
        CancellationToken cancellationToken)
    {
        var membership = await userRepository.FindShopMembershipAsync(userId, shopId, cancellationToken);
        if (!membership.IsError && !membership.Value.IsActive)
        {
            return ShopErrors.MembershipNotFound;
        }

        return membership;
    }
}
