using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Events;

public sealed record TillSessionOpenedDomainEvent(
    Guid ShopId,
    Guid SessionId,
    Guid TillId,
    Guid CashierId,
    string TillName,
    DateOnly BusinessDate,
    decimal OpeningFloat,
    bool IsOverride) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
