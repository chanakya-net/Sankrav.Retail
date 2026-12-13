using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("coverage_exception_stale", "public")]
    internal static bool? CoverageExceptionStaleValue(
        Guid? argument0,
        DateTimeOffset? argument1) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<CoverageExceptionStaleResult> CoverageExceptionStale(
        Guid? argument0,
        DateTimeOffset? argument1) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new CoverageExceptionStaleResult
            {
                Value = CoverageExceptionStaleValue(argument0, argument1)
            }));
}
