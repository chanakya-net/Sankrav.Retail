using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("slot_shop_eligible", "public")]
    internal static bool? SlotShopEligibleValue(
        Guid? argument0,
        Guid? argument1,
        DateTimeOffset? argument2,
        DateTimeOffset? argument3) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<SlotShopEligibleResult> SlotShopEligible(
        Guid? argument0,
        Guid? argument1,
        DateTimeOffset? argument2,
        DateTimeOffset? argument3) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new SlotShopEligibleResult
            {
                Value = SlotShopEligibleValue(argument0, argument1, argument2, argument3)
            }));
}
