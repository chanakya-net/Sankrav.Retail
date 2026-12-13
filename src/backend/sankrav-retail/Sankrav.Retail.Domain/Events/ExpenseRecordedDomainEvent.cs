using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record ExpenseRecordedDomainEvent(
    Guid ShopId,
    Guid ExpenseId,
    Guid CategoryId,
    decimal Amount,
    DateOnly ExpenseDate,
    ExpenseTreatment Treatment) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
