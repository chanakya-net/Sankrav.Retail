using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    [DbFunction("reduction_fence_shops", "public")]
    internal IQueryable<ReductionFenceShopsResult> ReductionFenceShops(
        Guid? argument0,
        Guid? argument1) => FromExpression(() => ReductionFenceShops(argument0, argument1));
}
