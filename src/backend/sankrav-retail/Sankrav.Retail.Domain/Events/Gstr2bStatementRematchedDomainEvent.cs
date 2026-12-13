using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Events;

public sealed record Gstr2bStatementRematchedDomainEvent(
    Guid ShopId,
    Guid ImportId,
    string RecipientGstin,
    int ReturnPeriod,
    int ImportVersion,
    int DocumentCount) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
