using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Events;

public sealed record TillSessionClosedDomainEvent(
    Guid ShopId,
    Guid SessionId,
    Guid TillId,
    Guid CashierId,
    string TillName,
    DateOnly BusinessDate,
    decimal OpeningFloat,
    decimal ExpectedCash,
    decimal CountedCash,
    decimal Variance,
    bool IsOverdue,
    bool AwaitingReview,
    string? Reason) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
