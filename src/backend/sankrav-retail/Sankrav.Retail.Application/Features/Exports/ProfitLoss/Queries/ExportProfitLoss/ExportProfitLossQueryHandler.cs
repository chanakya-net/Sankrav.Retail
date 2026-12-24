using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Time;
using Sankrav.Retail.Application.Features.Exports.ProfitLoss.DTOs;
using Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Wolverine.Attributes;

namespace Sankrav.Retail.Application.Features.Exports.ProfitLoss.Queries.ExportProfitLoss;

[WolverineHandler]
public sealed class ExportProfitLossQueryHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    ProfitLossReportBuilder reportBuilder,
    IProfitLossExcelExportRenderer excelRenderer,
    IBusinessClock businessClock)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<ProfitLossExportResult>> Handle(
        ExportProfitLossQuery query,
        CancellationToken cancellationToken)
    {
        var access = await ShopMemberAccess.LoadAsync(
            userRepository,
            shopRepository,
            query.UserId,
            query.ShopId,
            Errors.General.NotFound("user", query.UserId),
            cancellationToken);
        if (access.IsError)
        {
            return access.FirstError;
        }

        var (user, shop, membership) = access.Value;
        if (membership.Role == ShopRole.Staff)
        {
            return Errors.Export.UserIsNotOwnerOrManager;
        }

        var (from, to) = ProfitLossDateRange.Resolve(query.From, query.To, businessClock.Today(shop.BusinessTimeZoneId));
        if (!ProfitLossDateRange.IsOrdered(from, to))
        {
            return Errors.ExportsProfitLoss.InvalidDateRange;
        }

        if (ProfitLossDateRange.IsTooLong(from, to))
        {
            return Errors.ExportsProfitLoss.DateRangeTooLong;
        }

        var report = await reportBuilder.BuildAsync(
            (query.ShopId, shop.BusinessTimeZoneId),
            (from, to),
            query.Type,
            query.Search,
            shop.InventoryCostBasisSince,
            cancellationToken);

        var dataset = BuildDataset(query, shop, user, report);
        return await excelRenderer.RenderAsync(dataset, cancellationToken);
    }
#pragma warning restore CA1062

    private static ProfitLossExportDatasetDto BuildDataset(
        ExportProfitLossQuery query,
        Domain.Entities.Shop shop,
        Domain.Entities.User user,
        ProfitLossReportBuildResult report)
    {
        return new ProfitLossExportDatasetDto(
            ProfitLossExportProjection.ToMetadata(
                shop,
                user,
                report,
                query.Format ?? "xlsx",
                DateTimeOffset.UtcNow),
            ProfitLossExportProjection.ToSummary(report.Summary),
            report.Items.Select(ProfitLossExportProjection.ToRow).ToList());
    }
}
