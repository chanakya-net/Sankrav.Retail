using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Events;

public sealed record PostingPeriodClosedDomainEvent(
    Guid ShopId,
    Guid PostingPeriodId,
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
