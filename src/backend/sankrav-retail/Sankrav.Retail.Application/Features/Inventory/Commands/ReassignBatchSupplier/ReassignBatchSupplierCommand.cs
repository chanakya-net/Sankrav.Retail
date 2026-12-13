using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.Inventory.Commands.ReassignBatchSupplier;

public sealed record ReassignBatchSupplierCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid BatchId,
    Guid NewSupplierId,
    SessionClaims? Session);
