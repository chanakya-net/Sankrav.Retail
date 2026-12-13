using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record ReconciliationCaseEscalatedDomainEvent(
    Guid ShopId,
    Guid IssueId,
    Guid? SaleId,
    string DeviceId,
    string ClientSaleId,
    string? InvoiceNumber,
    ReconciliationIssueType IssueType,
    string IssueCode) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
