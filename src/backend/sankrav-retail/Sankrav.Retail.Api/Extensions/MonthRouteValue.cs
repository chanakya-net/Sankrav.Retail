using System.Globalization;

namespace Sankrav.Retail.Api.Extensions;

/// <summary>
/// A month named in a route as <c>yyyy-MM</c>, read as the first day of that month.
/// </summary>
internal static class MonthRouteValue
{
    public static bool TryParseStart(string? value, out DateOnly start)
    {
        start = default;
        if (value is null || value.Length != 7 || value[4] != '-')
        {
            return false;
        }

        return DateOnly.TryParseExact(
            $"{value}-01",
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out start);
    }
}
