using Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Sales.Queries.GetProfitLossReport;

public sealed class ProfitLossDateRangeTests
{
    private static readonly DateOnly Today = new(2026, 10, 21);

    [Theory]
    [InlineData("2026-01-01", "2026-03-31", false)]
    [InlineData("2026-01-01", "2026-04-01", true)]
    [InlineData("2026-01-01", "2026-01-01", false)]
    public void IsTooLong_CountsBothEndDatesUpToNinety(string from, string to, bool expected) =>
        Assert.Equal(expected, ProfitLossDateRange.IsTooLong(Date(from), Date(to)));

    [Theory]
    [InlineData(null, null, "2026-10-15", "2026-10-21")]
    [InlineData(null, "2026-05-31", "2026-05-25", "2026-05-31")]
    [InlineData("2026-10-01", null, "2026-10-01", "2026-10-21")]
    [InlineData("2026-07-24", null, "2026-07-24", "2026-10-21")]
    [InlineData("2026-07-23", null, "2026-07-23", "2026-10-20")]
    [InlineData("2024-01-01", null, "2024-01-01", "2024-03-30")]
    [InlineData("9999-12-31", null, "9999-12-31", "2026-10-21")]
    [InlineData("2020-01-01", "2026-01-01", "2020-01-01", "2026-01-01")]
    public void Resolve_FillsMissingDatesWithinTheLimit(string? from, string? to, string expectedFrom, string expectedTo)
    {
        var resolved = ProfitLossDateRange.Resolve(from is null ? null : Date(from), to is null ? null : Date(to), Today);

        Assert.Equal((Date(expectedFrom), Date(expectedTo)), resolved);
    }

    private static DateOnly Date(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd");
}
