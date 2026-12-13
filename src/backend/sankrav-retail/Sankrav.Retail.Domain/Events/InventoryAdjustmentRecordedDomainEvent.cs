using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record InventoryAdjustmentRecordedDomainEvent(
    Guid ShopId,
    Guid AdjustmentId,
    Guid ItemId,
    Guid InventoryBatchId,
    string AdjustmentNumber,
    InventoryAdjustmentDirection Direction,
    InventoryAdjustmentReason Reason,
    decimal Quantity,
    decimal UnitCost,
    decimal CostImpact,
    decimal BatchQuantityBefore,
    decimal BatchQuantityAfter) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
