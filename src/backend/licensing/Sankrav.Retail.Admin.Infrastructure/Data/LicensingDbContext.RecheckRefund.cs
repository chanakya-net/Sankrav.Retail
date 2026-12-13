using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("recheck_refund", "public")]
    internal static bool? RecheckRefundValue(
        Guid? argument0,
        Guid? argument1,
        DateTimeOffset? argument2,
        string? argument3) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<RecheckRefundResult> RecheckRefund(
        Guid? argument0,
        Guid? argument1,
        DateTimeOffset? argument2,
        string? argument3) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new RecheckRefundResult
            {
                Value = RecheckRefundValue(argument0, argument1, argument2, argument3)
            }));
}
