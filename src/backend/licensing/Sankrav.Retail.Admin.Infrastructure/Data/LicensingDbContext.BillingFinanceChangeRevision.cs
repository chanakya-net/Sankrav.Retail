using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("billing_finance_change_revision", "public")]
    internal static long? BillingFinanceChangeRevisionValue(
        Guid? argument0,
        Guid? argument1) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<BillingFinanceChangeRevisionResult> BillingFinanceChangeRevision(
        Guid? argument0,
        Guid? argument1) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new BillingFinanceChangeRevisionResult
            {
                Value = BillingFinanceChangeRevisionValue(argument0, argument1)
            }));
}
