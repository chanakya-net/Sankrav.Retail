using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.PurchaseOrders.Commands.ClosePurchaseOrder;

public sealed record ClosePurchaseOrderCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid PurchaseOrderId,
    string? Reason,
    SessionClaims? Session);
