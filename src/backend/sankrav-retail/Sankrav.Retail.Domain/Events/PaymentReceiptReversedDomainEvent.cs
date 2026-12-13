using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record PaymentReceiptReversedDomainEvent(
    Guid ShopId,
    Guid ReceiptId,
    Guid ReversalId,
    PaymentPartyType PartyType,
    Guid PartyId,
    decimal Amount,
    string Reason,
    DateOnly BusinessDate) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
