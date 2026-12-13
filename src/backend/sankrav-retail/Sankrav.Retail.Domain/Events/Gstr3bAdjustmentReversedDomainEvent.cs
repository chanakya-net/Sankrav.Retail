using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record Gstr3bAdjustmentReversedDomainEvent(
    Guid ShopId,
    Guid ReversalAdjustmentId,
    Guid OriginalAdjustmentId,
    Guid ReturnPeriodId,
    Gstr3bRowCode Row,
    Gstr3bAdjustmentBasis Basis,
    decimal? TaxableValue,
    decimal Igst,
    decimal Cgst,
    decimal Sgst,
    decimal Cess,
    string Reason) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
