using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    [DbFunction("claimable_export_job_shops", "public")]
    internal IQueryable<ClaimableExportJobShopsResult> ClaimableExportJobShops(
        DateTimeOffset? argument0,
        Guid? argument1) => FromExpression(() => ClaimableExportJobShops(argument0, argument1));
}
