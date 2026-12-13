using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.GstLedger;

public sealed record UndocumentedSale(
    Guid SaleId,
    string InvoiceNumber,
    DateOnly BusinessDate,
    decimal Total,
    SaleSource Source,
    Guid? ReviewIssueId,
    string? ReasonCode);

public sealed record GstOutwardLedgerGaps(
    IReadOnlyList<UndocumentedSale> Undocumented,
    int UnprojectedSales);

public interface IGstOutwardLedgerReader
{
    Task<GstOutwardLedgerGaps> ReadGapsAsync(
        Guid shopId,
        GstReturnMonth fromMonth,
        GstReturnMonth toMonth,
        CancellationToken cancellationToken = default);
}
