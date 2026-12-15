using ErrorOr;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using ShopErrors = Sankrav.Retail.Application.Common.Errors.Errors.Shop;

namespace Sankrav.Retail.Application.Common.Security;

/// <summary>
/// The actor, the shop and the actor's membership of it, loaded by the user, shop and membership lookups
/// that open most shop-scoped reads. Each lookup runs in that order and refuses on the first one missing.
/// </summary>
public readonly record struct ShopMemberAccess(User User, Shop Shop, ShopMembership Membership)
{
    internal static async Task<ErrorOr<ShopMemberAccess>> LoadAsync(
        IUserRepository userRepository,
        IShopRepository shopRepository,
        Guid userId,
        Guid shopId,
        Error userNotFound,
        CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return userNotFound;
        }

        var shop = await shopRepository.GetByIdAsync(shopId, cancellationToken);
        if (shop is null)
        {
            return ShopErrors.ShopNotFound;
        }

        var membership = await shopRepository.GetMembershipAsync(userId, shopId, cancellationToken);
        if (membership is null)
        {
            return ShopErrors.MembershipNotFound;
        }

        return new ShopMemberAccess(user, shop, membership);
    }
}
