using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("due_entitlement_verification", "public")]
    internal IQueryable<DueEntitlementVerificationResult> DueEntitlementVerification(
        DateTimeOffset? argument0) => FromExpression(() => DueEntitlementVerification(argument0));
}
