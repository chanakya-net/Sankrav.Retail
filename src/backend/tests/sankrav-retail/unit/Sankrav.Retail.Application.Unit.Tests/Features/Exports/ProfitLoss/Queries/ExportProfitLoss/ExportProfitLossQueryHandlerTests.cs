using ErrorOr;
using Sankrav.Retail.Application.Features.Exports.ProfitLoss;
using Sankrav.Retail.Application.Features.Exports.ProfitLoss.Queries.ExportProfitLoss;
using Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;
using Sankrav.Retail.Application.Unit.Tests.Common.Time;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Exports.ProfitLoss.Queries.ExportProfitLoss;

public sealed class ExportProfitLossQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenOnlyFromIsGivenAndResolvesAfterToday_ReturnsInvalidDateRange()
    {
        var result = await HandleForPeriodAsync(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30), to: null);

        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        Assert.Equal("Exports.ProfitLoss.InvalidDateRange", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WhenThePeriodIsLongerThanNinetyDays_ReturnsDateRangeTooLong()
    {
        var result = await HandleForPeriodAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 1));

        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        Assert.Equal("Exports.ProfitLoss.DateRangeTooLong", result.FirstError.Code);
    }

    private static async Task<ErrorOr<ProfitLossExportResult>> HandleForPeriodAsync(DateOnly from, DateOnly? to)
    {
        var userRepository = Substitute.For<IUserRepository>();
        var shopRepository = Substitute.For<IShopRepository>();
        var user = User.FromAccount("export@test.com", "Export User");
        var shop = Shop.Create("Test Shop", "123 Main St", "City", "State", "560001", null, null, null);
        userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>())
            .Returns(ShopMembership.Create(shop.Id, user.Id, ShopRole.Owner, true));

        // The range is rejected before the report builder or renderer is touched.
        var handler = new ExportProfitLossQueryHandler(
            userRepository,
            shopRepository,
            null!,
            Substitute.For<IProfitLossExcelExportRenderer>(),
            BusinessTestDoubles.RealClock());

        return await handler.Handle(
            new ExportProfitLossQuery(user.Id, shop.Id, from, to),
            CancellationToken.None);
    }
}
