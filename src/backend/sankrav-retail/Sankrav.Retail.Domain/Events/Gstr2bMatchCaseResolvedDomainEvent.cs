using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record Gstr2bMatchCaseResolvedDomainEvent(
    Guid ShopId,
    Guid CaseId,
    string RecipientGstin,
    int ReturnPeriod,
    Gstr2bCaseAction Resolution,
    Gstr2bMatchOutcome Outcome,
    Guid? LinkedSupplierBillId,
    Gstr2bIneligibilityReason? IneligibilityReason,
    int? DeferredToPeriod,
    string? Reason) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
