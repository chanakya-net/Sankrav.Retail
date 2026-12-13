using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.PurchaseOrders.Commands.CancelPurchaseOrder;

public sealed record CancelPurchaseOrderCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid PurchaseOrderId,
    string? Reason,
    SessionClaims? Session);
