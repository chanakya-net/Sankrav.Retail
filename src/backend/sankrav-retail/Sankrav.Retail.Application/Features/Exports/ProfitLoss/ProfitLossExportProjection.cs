using Sankrav.Retail.Application.Features.Exports.ProfitLoss.DTOs;
using Sankrav.Retail.Application.Features.Sales.DTOs;
using Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Application.Features.Exports.ProfitLoss;

/// <summary>
/// Projects a built profit and loss report into the export metadata, summary and rows shared by the
/// synchronous export and the streaming export job.
/// </summary>
public static class ProfitLossExportProjection
{
#pragma warning disable CA1062 // An explicit null guard would change exception behavior.
    public static ProfitLossExportMetadataDto ToMetadata(
        Shop shop,
        User user,
        ProfitLossReportBuildResult report,
        string format,
        DateTimeOffset generatedAt)
    {
        return new ProfitLossExportMetadataDto(
            shop.Name,
            shop.Address,
            $"{user.FirstName} {user.LastName}".Trim(),
            generatedAt,
            report.From,
            report.To,
            report.Type,
            report.Search,
            format,
            shop.BusinessTimeZoneId);
    }

    public static ProfitLossExportSummaryDto ToSummary(ProfitLossSummaryDto summary)
    {
        return new ProfitLossExportSummaryDto(
            summary.NetProfitAfterTax,
            summary.RevenueIncludingTax,
            summary.TotalCost,
            summary.AverageMarginPercent,
            summary.InvoiceCount,
            summary.ReturnCount,
            summary.AdjustmentCount,
            summary.Economics,
            summary.CancellationAmount,
            summary.CancellationCount);
    }

    public static ProfitLossExportRowDto ToRow(ProfitLossReportItemDto row)
    {
        return new ProfitLossExportRowDto(
            row.ReferenceNumber,
            row.OccurredAt,
            row.RowType,
            row.PartyName,
            row.TotalCost,
            row.WastageCost,
            row.RevenueBeforeTax,
            row.RevenueAfterTax,
            row.ProfitBeforeTax,
            row.ProfitAfterTax,
            row.MarginPercent,
            row.Economics,
            row.IsReversal);
    }
#pragma warning restore CA1062
}
