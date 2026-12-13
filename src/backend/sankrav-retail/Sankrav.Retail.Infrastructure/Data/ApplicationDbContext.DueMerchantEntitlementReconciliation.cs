using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    [DbFunction("due_merchant_entitlement_reconciliation", "public")]
    internal IQueryable<DueMerchantEntitlementReconciliationResult> DueMerchantEntitlementReconciliation(
        DateTimeOffset? argument0) => FromExpression(() => DueMerchantEntitlementReconciliation(argument0));
}
