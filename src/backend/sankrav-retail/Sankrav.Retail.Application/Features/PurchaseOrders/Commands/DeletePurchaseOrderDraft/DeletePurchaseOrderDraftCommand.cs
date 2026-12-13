using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.PurchaseOrders.Commands.DeletePurchaseOrderDraft;

public sealed record DeletePurchaseOrderDraftCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid PurchaseOrderId,
    SessionClaims? Session);
