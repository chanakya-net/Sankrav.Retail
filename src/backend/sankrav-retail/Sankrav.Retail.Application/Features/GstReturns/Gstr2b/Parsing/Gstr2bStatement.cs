using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.GstReturns.Gstr2b.Parsing;

public sealed record Gstr2bStatement(
    string RecipientGstin,
    GstReturnMonth ReturnPeriod,
    string? SchemaVersion,
    DateOnly? GeneratedOn,
    IReadOnlyList<Gstr2bDocumentData> Documents);
