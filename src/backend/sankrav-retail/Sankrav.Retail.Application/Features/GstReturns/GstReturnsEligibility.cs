using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Application.Features.GstReturns;

public static class GstReturnsEligibility
{
#pragma warning disable CA1062 // An explicit null guard on shop would change exception behavior.
    public static bool CanUse(Shop shop)
    {
        var gstin = Gstin.Normalize(shop.GstNumber);
        return shop.TaxRegime == TaxRegime.Regular && gstin is not null && Gstin.IsValid(gstin);
    }
#pragma warning restore CA1062
}
