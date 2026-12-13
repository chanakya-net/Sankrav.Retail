using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Events;

public sealed record PurchaseOrderDeletedDomainEvent(
    Guid ShopId,
    Guid PurchaseOrderId,
    Guid? SupplierId,
    string PurchaseOrderNumber) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
