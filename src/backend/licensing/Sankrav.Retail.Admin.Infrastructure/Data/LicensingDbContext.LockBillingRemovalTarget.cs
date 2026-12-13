using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("lock_billing_removal_target", "public")]
    internal IQueryable<LockBillingRemovalTargetResult> LockBillingRemovalTarget(
        Guid? argument0) => FromExpression(() => LockBillingRemovalTarget(argument0));
}
