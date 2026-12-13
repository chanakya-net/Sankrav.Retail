using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Events;

public sealed record SupplierReturnCreditAcceptedDomainEvent(
    Guid ShopId,
    Guid SupplierReturnId,
    Guid SupplierId,
    string ReturnNumber,
    Guid? CreditId,
    decimal AcceptedAmount,
    int CreditLineCount) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
