using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Exports.Sales.Services;
using Sankrav.Retail.Application.Features.Exports.Tally;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Infrastructure.Services.Exports;

/// <summary>
/// Projects the Tally profile, reads the frozen party ledger names and seeds the party directory within
/// the source-row read budget. It reads only; callers take any export locks before calling it.
/// </summary>
public sealed class TallyLedgerPreparer(
    ITallyProfileStore profiles,
    TallyExportTracking tracking,
    TallyExportCatalog catalog)
{
    internal async Task<ErrorOr<(TallyProfileDto Profile, TallyLedgerResolver Ledgers, int RemainingBudget)>> PrepareAsync(
        Guid shopId,
        ShopTallySettings settings,
        TallyExportScope scope,
        CancellationToken cancellationToken)
    {
        var mappings = await profiles.GetMappingsAsync(shopId, cancellationToken);
        var profile = TallyProfileProjection.Project(settings, mappings);
        var frozen = await tracking.ReadPartyNamesAsync(
            shopId,
            (int)ExportReadLimits.SourceRows - mappings.Count,
            cancellationToken);
        var masterBudget = (int)ExportReadLimits.SourceRows - mappings.Count - frozen.Count;
        if (masterBudget < 0)
        {
            return Errors.Export.ReadLimitExceeded(
                ExportReadLimits.SourceRows,
                mappings.Count + frozen.Count,
                "tally",
                "xml");
        }

        var ledgers = new TallyLedgerResolver(profile, frozen, scope);
        var parties = await catalog.SeedPartiesAsync(shopId, ledgers, masterBudget, cancellationToken);
        if (parties.IsError)
        {
            return parties.Errors;
        }

        return (profile, ledgers, masterBudget - parties.Value);
    }
}
