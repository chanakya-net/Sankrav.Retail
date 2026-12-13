using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record PaymentAllocationCreatedDomainEvent(
    Guid ShopId,
    Guid AllocationId,
    Guid ReceiptId,
    PaymentAllocationTargetType TargetType,
    Guid TargetId,
    decimal Amount) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
