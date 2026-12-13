using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record PaymentAllocationReleasedDomainEvent(
    Guid ShopId,
    Guid AllocationId,
    Guid ReceiptId,
    Guid ReversalId,
    PaymentAllocationTargetType TargetType,
    Guid TargetId,
    decimal Amount,
    string Reason) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
