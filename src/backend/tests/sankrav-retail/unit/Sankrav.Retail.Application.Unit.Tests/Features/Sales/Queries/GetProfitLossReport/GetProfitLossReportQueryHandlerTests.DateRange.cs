using ErrorOr;
using Sankrav.Retail.Application.Features.Sales.DTOs;
using Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Sales.Queries.GetProfitLossReport;

public partial class GetProfitLossReportQueryHandlerTests
{
    [Theory]
    [InlineData("2026-01-01", "2026-04-01", "Sales.ProfitLoss.DateRangeTooLong")]
    [InlineData("2026-10-22", null, "Sales.ProfitLoss.InvalidDateRange")]
    public async Task Handle_WhenThePeriodIsNotAllowed_ReadsNothing(string from, string? to, string expectedCode)
    {
        var result = await HandleForPeriodAsync(from, to);

        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        Assert.Equal(expectedCode, result.FirstError.Code);
        await _saleRepository.DidNotReceive().GetByShopAndDateRangeAsync(
            Arg.Any<Guid>(),
            Arg.Any<DateOnly>(),
            Arg.Any<DateOnly>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenOnlyAnOldStartIsGiven_ReportsNinetyDaysAndSaysSo()
    {
        var result = await HandleForPeriodAsync("2026-01-01", to: null);

        Assert.False(result.IsError);
        Assert.Equal(new DateOnly(2026, 1, 1), result.Value.AppliedFilters.From);
        Assert.Equal(new DateOnly(2026, 3, 31), result.Value.AppliedFilters.To);
    }

    private async Task<ErrorOr<ProfitLossReportResultDto>> HandleForPeriodAsync(string from, string? to)
    {
        var user = MakeUser();
        var shop = MakeShop();
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(MakeMembership(shop.Id, user.Id));
        var query = new GetProfitLossReportQuery(
            user.Id,
            shop.Id,
            From: DateOnly.ParseExact(from, "yyyy-MM-dd"),
            To: to is null ? null : DateOnly.ParseExact(to, "yyyy-MM-dd"));

        return await CreateHandler().Handle(query, CancellationToken.None);
    }
}
