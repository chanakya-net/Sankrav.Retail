using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    [DbFunction("reduction_observe_shops", "public")]
    internal IQueryable<ReductionObserveShopsResult> ReductionObserveShops(
        Guid? argument0,
        Guid[]? argument1) => FromExpression(() => ReductionObserveShops(argument0, argument1));
}
