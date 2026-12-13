using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record OfflineInvoicePostedDomainEvent(
    Guid ShopId,
    Guid SaleId,
    string InvoiceNumber,
    string? DeviceId,
    string? ClientSaleId,
    decimal TotalAmount,
    decimal TotalTaxAmount,
    decimal PaidAmount,
    decimal DueAmount,
    PaymentMethod PaymentMethod,
    int LineCount,
    DateOnly BusinessDate) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
