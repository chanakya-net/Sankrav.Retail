using Sankrav.Retail.Admin.Domain.Entities;

namespace Sankrav.Retail.Admin.Application.Catalogue;

/// <summary>What a retirement and its recovery answer for a recorded retirement.</summary>
internal static class PlanRetirementViews
{
    internal static PlanRetirementView View(CatalogueRetirement row) =>
        new(row.OperationKey, row.PlanId, row.VersionId, row.ExpectedVersion, row.Reason, row.RetiredAt);
}
