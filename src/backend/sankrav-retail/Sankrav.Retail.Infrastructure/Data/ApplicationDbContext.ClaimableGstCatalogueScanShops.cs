using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{
    [DbFunction("claimable_gst_catalogue_scan_shops", "public")]
    internal IQueryable<ClaimableGstCatalogueScanShopsResult> ClaimableGstCatalogueScanShops(
        DateTimeOffset? argument0,
        Guid? argument1) => FromExpression(() => ClaimableGstCatalogueScanShops(argument0, argument1));
}
