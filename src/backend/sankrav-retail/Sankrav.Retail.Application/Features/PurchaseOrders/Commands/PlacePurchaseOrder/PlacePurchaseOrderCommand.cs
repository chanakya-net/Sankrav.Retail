using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.PurchaseOrders.Commands.PlacePurchaseOrder;

public sealed record PlacePurchaseOrderCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid PurchaseOrderId,
    SessionClaims? Session = null);
