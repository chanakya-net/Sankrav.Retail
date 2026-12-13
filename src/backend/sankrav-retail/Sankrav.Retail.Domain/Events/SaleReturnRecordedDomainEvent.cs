using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record SaleReturnRecordedDomainEvent(
    Guid ShopId,
    Guid SaleReturnId,
    Guid SaleId,
    string ReturnNumber,
    decimal TotalRefundAmount,
    decimal DueReductionAmount,
    decimal PayoutAmount,
    ReturnPayoutDestination? PayoutDestination,
    decimal TotalTaxAmount,
    int LineCount,
    DateOnly BusinessDate) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
