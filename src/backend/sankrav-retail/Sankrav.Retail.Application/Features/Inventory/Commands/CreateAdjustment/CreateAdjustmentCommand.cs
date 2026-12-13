using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Inventory.Commands.CreateAdjustment;

public sealed record CreateAdjustmentCommand(
    Guid BatchId,
    Guid ActorUserId,
    Guid ActiveShopId,
    InventoryAdjustmentDirection Direction,
    InventoryAdjustmentReason Reason,
    decimal Quantity,
    DateTimeOffset? PerformedAt,
    string? Notes,
    SessionClaims? Session = null)
{
    public override string ToString() => nameof(CreateAdjustmentCommand);
}
