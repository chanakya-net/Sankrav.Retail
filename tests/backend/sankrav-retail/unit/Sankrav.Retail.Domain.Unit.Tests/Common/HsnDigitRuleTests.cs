using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Unit.Tests.Common;

public class HsnDigitRuleTests
{
    [Theory]
    [InlineData(AggregateTurnoverBand.UpToFiveCrore, EInvoiceStatus.BelowThreshold, 4)]
    [InlineData(AggregateTurnoverBand.UpToFiveCrore, EInvoiceStatus.Exempt, 4)]
    [InlineData(AggregateTurnoverBand.AboveFiveCrore, EInvoiceStatus.BelowThreshold, 6)]
    [InlineData(AggregateTurnoverBand.AboveFiveCrore, EInvoiceStatus.Exempt, 6)]
    [InlineData(null, EInvoiceStatus.BelowThreshold, 4)]
    [InlineData(null, EInvoiceStatus.NotAttested, 4)]
    [InlineData(null, EInvoiceStatus.Exempt, 6)]
    public void MinimumDigits_BandWinsOverEInvoiceStatus_AndNullBandFallsBack(
        AggregateTurnoverBand? band,
        EInvoiceStatus eInvoiceStatus,
        int expected)
    {
        Assert.Equal(expected, HsnDigitRule.MinimumDigits(band, eInvoiceStatus));
    }
}
