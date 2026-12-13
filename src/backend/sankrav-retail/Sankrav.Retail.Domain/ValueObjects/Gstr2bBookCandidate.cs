using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.ValueObjects;

public sealed record Gstr2bBookCandidate(
    Guid SupplierBillId,
    string SupplierGstin,
    string SupplierName,
    Gstr2bDocumentKind DocumentKind,
    string DocumentNumber,
    DateOnly DocumentDate,
    DateOnly BookingDate,
    DateTimeOffset RecordedAt,
    decimal DocumentValue,
    string PlaceOfSupplyStateCode,
    bool ReverseCharge,
    Gstr2bAmounts Amounts);
