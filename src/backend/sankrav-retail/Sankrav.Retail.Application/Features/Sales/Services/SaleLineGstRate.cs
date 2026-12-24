using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Sales.Services;

/// <summary>
/// Finds sale lines whose GST rate was changed at the till. Only an owner or manager may post one.
/// A rate set on either the lot or its item counts as unchanged, because editing an item leaves its lots as they were.
/// </summary>
internal static class SaleLineGstRate
{
    internal static bool MayChange(ShopRole? role) => role is ShopRole.Owner or ShopRole.Manager;

    /// <summary>The changed lines, each with the rate the till should go back to.</summary>
    internal static IReadOnlyList<AffectedSaleLine> ChangedLines(IReadOnlyList<ValidatedSaleLine> lines, SalesGstMode mode)
    {
        if (mode == SalesGstMode.NoGst)
        {
            return [];
        }

        var changed = new List<AffectedSaleLine>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var ownRate = line.Batch?.TaxRatePercent ?? line.Service?.TaxRatePercent;
            var rate = line.Command.TaxRatePercent;
            if (rate != ownRate && rate != line.Item?.DefaultTaxRatePercent)
            {
                changed.Add(new AffectedSaleLine(i + 1, line.Command.ItemName, line.Command.Barcode, ownRate));
            }
        }

        return changed;
    }
}
