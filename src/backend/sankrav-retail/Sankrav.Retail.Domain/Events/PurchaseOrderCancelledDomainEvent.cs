using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Events;

public sealed record PurchaseOrderCancelledDomainEvent(
    Guid ShopId,
    Guid PurchaseOrderId,
    Guid? SupplierId,
    string PurchaseOrderNumber,
    string CancellationReason) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
