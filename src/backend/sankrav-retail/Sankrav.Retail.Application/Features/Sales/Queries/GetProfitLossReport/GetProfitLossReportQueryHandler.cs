using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Common.Time;
using Sankrav.Retail.Application.Features.Sales.DTOs;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;

public sealed class GetProfitLossReportQueryHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    ProfitLossReportBuilder reportBuilder,
    IBusinessClock businessClock)
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<ProfitLossReportResultDto>> Handle(
        GetProfitLossReportQuery query,
        CancellationToken cancellationToken)
    {
        var access = await ShopMemberAccess.LoadAsync(
            userRepository,
            shopRepository,
            query.UserId,
            query.ShopId,
            Errors.User.NotFound,
            cancellationToken);
        if (access.IsError)
        {
            return access.FirstError;
        }

        var shop = access.Value.Shop;

        var today = businessClock.Today(shop.BusinessTimeZoneId);
        var (from, to) = ProfitLossDateRange.Resolve(query.From, query.To, today);
        if (!ProfitLossDateRange.IsOrdered(from, to))
        {
            return Errors.SalesProfitLoss.InvalidDateRange;
        }

        if (ProfitLossDateRange.IsTooLong(from, to))
        {
            return Errors.SalesProfitLoss.DateRangeTooLong;
        }

        var pageNumber = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize < 1 ? DefaultPageSize : Math.Min(query.PageSize, MaxPageSize);
        var report = await reportBuilder.BuildAsync(
            (query.ShopId, shop.BusinessTimeZoneId),
            (from, to),
            query.Type,
            query.Search,
            shop.InventoryCostBasisSince,
            cancellationToken);

        var pageItems = report.Items
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new ProfitLossReportResultDto(
            pageItems,
            report.Items.Count,
            pageNumber,
            pageSize,
            report.Summary,
            new ProfitLossAppliedFiltersDto(report.From, report.To, report.Type, report.Search, pageNumber, pageSize));
    }
#pragma warning restore CA1062
}
