using System.Text.RegularExpressions;

namespace Sankrav.Retail.Application.Features.Shops.Commands;

/// <summary>
/// The GSTIN shape check shared by the create and update shop validators. It checks the shape only,
/// not the checksum or state code that <c>Gstin.IsValid</c> also checks.
/// </summary>
internal static partial class ShopGstNumberShape
{
    [GeneratedRegex(
        "^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        250)]
    private static partial Regex Pattern();

    public static bool IsEmptyOrWellFormed(string? value) =>
        string.IsNullOrWhiteSpace(value) || Pattern().IsMatch(value.Trim());
}
