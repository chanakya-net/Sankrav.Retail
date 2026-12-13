using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record OfflineSubmissionReceivedDomainEvent(
    Guid ShopId,
    Guid SubmissionId,
    string DeviceId,
    string ClientSaleId,
    string InvoiceNumber,
    OfflineSubmissionSource Source,
    DateTimeOffset ClaimedSoldAt) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
