using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("refund_target_shops", "public")]
    internal IQueryable<RefundTargetShopsResult> RefundTargetShops(
        Guid? argument0,
        Guid? argument1,
        DateTimeOffset? argument2) => FromExpression(() => RefundTargetShops(argument0, argument1, argument2));
}
