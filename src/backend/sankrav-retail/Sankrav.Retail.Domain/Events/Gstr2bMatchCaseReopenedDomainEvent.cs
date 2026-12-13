using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record Gstr2bMatchCaseReopenedDomainEvent(
    Guid ShopId,
    Guid CaseId,
    string RecipientGstin,
    int ReturnPeriod,
    Gstr2bCaseAction? PriorResolution,
    Gstr2bMatchOutcome Outcome) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
