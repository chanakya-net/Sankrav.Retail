using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record ReconciliationIssueRaisedDomainEvent(
    Guid ShopId,
    Guid IssueId,
    Guid? SaleId,
    Guid? OfflineSubmissionId,
    string DeviceId,
    string ClientSaleId,
    string? InvoiceNumber,
    ReconciliationIssueType IssueType,
    string IssueCode) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
