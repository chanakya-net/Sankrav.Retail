using Sankrav.Retail.Application.Common.Licensing;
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
        var user = await userRepository.GetByIdAsync(query.UserId, cancellationToken);
        if (user is null)
        {
            return Errors.General.NotFound(nameof(user), query.UserId);
        }

        var shop = await shopRepository.GetByIdAsync(query.ShopId, cancellationToken);
        if (shop is null)
        {
            return Errors.Shop.ShopNotFound;
        }

        var membership = await shopRepository.GetMembershipAsync(query.UserId, query.ShopId, cancellationToken);
        if (membership is null)
        {
            return Errors.Shop.MembershipNotFound;
        }

        if (membership.Role == ShopRole.Staff)
        {
            return Errors.Export.UserIsNotOwnerOrManager;
        }

        var to = query.To ?? businessClock.Today(shop.BusinessTimeZoneId);
        var from = query.From ?? to.AddDays(-6);
        if (!ProfitLossExportRange.IsValid(from, to))
        {
            return Error.Validation(ProfitLossExportRange.ErrorCode, ProfitLossExportRange.Message);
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
