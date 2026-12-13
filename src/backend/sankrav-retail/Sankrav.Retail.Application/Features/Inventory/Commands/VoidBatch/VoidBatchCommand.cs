using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.Inventory.Commands.VoidBatch;

public sealed record VoidBatchCommand(
    Guid BatchId,
    Guid ActorUserId,
    Guid ActiveShopId,
    SessionClaims? Session);
