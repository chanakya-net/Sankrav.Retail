using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record InventoryAdjustmentVoidedDomainEvent(
    Guid ShopId,
    Guid AdjustmentId,
    Guid ItemId,
    Guid InventoryBatchId,
    string AdjustmentNumber,
    InventoryAdjustmentDirection Direction,
    decimal Quantity,
    string VoidReason) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
