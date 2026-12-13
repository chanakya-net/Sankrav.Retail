using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("billing_inviter_is_current", "public")]
    internal static bool? BillingInviterIsCurrentValue(
        Guid? argument0) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<BillingInviterIsCurrentResult> BillingInviterIsCurrent(
        Guid? argument0) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new BillingInviterIsCurrentResult
            {
                Value = BillingInviterIsCurrentValue(argument0)
            }));
}
