using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Events;

public sealed record BatchDispositionRecordedDomainEvent(
    Guid ShopId,
    Guid DispositionChangeId,
    Guid ItemId,
    Guid InventoryBatchId,
    Guid? RootChangeId,
    string DispositionAction,
    decimal Quantity,
    string SourceKind,
    Guid SourceId,
    string ReasonCode,
    DateOnly BusinessDate,
    Guid? InventoryAdjustmentId) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
