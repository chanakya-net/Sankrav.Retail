namespace Sankrav.Retail.Application.Features.Exports.ProfitLoss.Queries.ExportProfitLoss;

public static class ProfitLossExportRange
{
    public static bool IsValid(DateOnly from, DateOnly to) => from <= to;
}
