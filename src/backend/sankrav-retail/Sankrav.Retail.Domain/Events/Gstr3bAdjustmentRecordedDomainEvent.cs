using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record Gstr3bAdjustmentRecordedDomainEvent(
    Guid ShopId,
    Guid AdjustmentId,
    Guid ReturnPeriodId,
    Gstr3bRowCode Row,
    Gstr3bAdjustmentBasis Basis,
    decimal? TaxableValue,
    decimal Igst,
    decimal Cgst,
    decimal Sgst,
    decimal Cess,
    string Reason,
    Guid? RcmDocumentId) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
