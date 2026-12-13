using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record SaleRecordedDomainEvent(
    Guid ShopId,
    Guid SaleId,
    string InvoiceNumber,
    decimal TotalAmount,
    decimal TotalTaxAmount,
    decimal PaidAmount,
    decimal DueAmount,
    decimal CreditNoteAppliedAmount,
    PaymentMethod PaymentMethod,
    int LineCount,
    DateOnly BusinessDate) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
