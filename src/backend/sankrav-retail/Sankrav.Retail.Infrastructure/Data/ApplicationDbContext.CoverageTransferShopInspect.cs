using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

#pragma warning disable IB1004 // Keep the database function signature and parameter order.
    [DbFunction("coverage_transfer_shop_inspect", "public")]
    internal IQueryable<CoverageTransferShopInspectResult> CoverageTransferShopInspect(
        Guid? argument0,
        Guid? argument1,
        Guid? argument2,
        Guid? argument3,
        Guid? argument4,
        Guid? argument5,
        Guid? argument6,
        long? argument7,
        long? argument8,
        string? argument9,
        DateTimeOffset? argument10) =>
#pragma warning restore IB1004
        FromExpression(
            () => CoverageTransferShopInspect(
            argument0,
            argument1,
            argument2,
            argument3,
            argument4,
            argument5,
            argument6,
            argument7,
            argument8,
            argument9,
            argument10));
}
