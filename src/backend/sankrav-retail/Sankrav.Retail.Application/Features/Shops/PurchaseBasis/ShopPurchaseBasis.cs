using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Shops.PurchaseBasis;

public sealed record ShopPurchaseBasisDto(
    SupplierPayableBasis SupplierPayableBasis,
    DateOnly? SupplierPayableBasisSince,
    InventoryCostBasis InventoryCostBasis,
    DateOnly? InventoryCostBasisSince)
{
    internal static ShopPurchaseBasisDto From(Shop shop) =>
        new(shop.SupplierPayableBasis, shop.SupplierPayableBasisSince, shop.InventoryCostBasis, shop.InventoryCostBasisSince);
}

public sealed record GetShopPurchaseBasisQuery(Guid ShopId, Guid ActorId);

public sealed record SwitchShopPurchaseBasisCommand(
    Guid ShopId,
    Guid ActorId,
    FinancialOperationType Operation,
    DateOnly? EffectiveFrom,
    string OperationKey,
    SessionClaims? Session);
