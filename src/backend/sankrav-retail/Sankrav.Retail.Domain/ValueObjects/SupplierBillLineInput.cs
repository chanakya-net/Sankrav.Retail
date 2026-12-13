using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.ValueObjects;

public sealed record SupplierBillLineInput(
    Guid? ReceiptValueId,
    Guid? ItemId,
    Guid? ServiceId,
    string Description,
    string HsnSac,
    string Uqc,
    decimal Quantity,
    GstSupplyClass SupplyClass,
    decimal TaxableValue,
    decimal RatePercent,
    decimal CessRatePercent,
    GstInwardTaxAmounts Tax,
    ItcEligibility ItcEligibility,
    ItcNature ItcNature);
