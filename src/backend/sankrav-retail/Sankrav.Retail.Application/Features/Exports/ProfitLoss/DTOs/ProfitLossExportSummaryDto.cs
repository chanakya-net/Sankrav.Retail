using Sankrav.Retail.Application.Features.Sales.DTOs;

namespace Sankrav.Retail.Application.Features.Exports.ProfitLoss.DTOs;

public sealed record ProfitLossExportSummaryDto(
    decimal NetProfitAfterTax,
    decimal RevenueIncludingTax,
    decimal TotalCost,
    decimal? AverageMarginPercent,
    int InvoiceCount,
    int ReturnCount,
    int AdjustmentCount,
    ProfitLossEconomicsDto Economics,
    decimal CancellationAmount = 0m,
    int CancellationCount = 0);
