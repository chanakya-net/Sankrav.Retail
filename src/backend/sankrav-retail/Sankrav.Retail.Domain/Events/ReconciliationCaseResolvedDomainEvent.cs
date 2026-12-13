using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record ReconciliationCaseResolvedDomainEvent(
    Guid ShopId,
    Guid IssueId,
    Guid? SaleId,
    string DeviceId,
    string ClientSaleId,
    string? InvoiceNumber,
    ReconciliationIssueType IssueType,
    string IssueCode,
    ReconciliationAction Resolution,
    string Reason,
    Guid? LinkedOperationId,
    Guid? ResolutionStockTransactionId) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
