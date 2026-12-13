using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("due_scheduled_capacity_reductions", "public")]
    internal IQueryable<DueScheduledCapacityReductionsResult> DueScheduledCapacityReductions(
        DateTimeOffset? argument0) => FromExpression(() => DueScheduledCapacityReductions(argument0));
}
