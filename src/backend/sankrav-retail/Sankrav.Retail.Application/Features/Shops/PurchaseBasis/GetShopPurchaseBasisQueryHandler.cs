using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Shops.PurchaseBasis;

public sealed class GetShopPurchaseBasisQueryHandler(IShopRepository shops)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<ShopPurchaseBasisDto>> HandleAsync(GetShopPurchaseBasisQuery query, CancellationToken ct)
    {
        var role = await shops.GetActiveRoleAsync(query.ActorId, query.ShopId, ct);
        if (role is not (ShopRole.Owner or ShopRole.Manager))
        {
            return Errors.Supplier.UserIsNotOwnerOrManager;
        }

        var shop = await shops.GetByIdAsync(query.ShopId, ct);
        return shop is null ? Errors.Shop.ShopNotFound : ShopPurchaseBasisDto.From(shop);
    }
#pragma warning restore CA1062
}
