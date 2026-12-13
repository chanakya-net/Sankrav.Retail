using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("coverage_transfer_account_exists", "public")]
    internal static bool? CoverageTransferAccountExistsValue(
        Guid? argument0) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<CoverageTransferAccountExistsResult> CoverageTransferAccountExists(
        Guid? argument0) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new CoverageTransferAccountExistsResult
            {
                Value = CoverageTransferAccountExistsValue(argument0)
            }));
}
