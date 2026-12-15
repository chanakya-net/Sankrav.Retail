namespace Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;

/// <summary>The P&amp;L row type filters a caller may ask for. Matching ignores case, and no filter means all rows.</summary>
internal static class ProfitLossTypeFilter
{
    private static readonly string[] AllowedTypes = ["all", "sale", "saleReturn", "saleCancellation", "inventoryAdjustment"];

    public static bool IsAllowed(string? type) =>
        type is null || AllowedTypes.Contains(type, StringComparer.OrdinalIgnoreCase);
}
