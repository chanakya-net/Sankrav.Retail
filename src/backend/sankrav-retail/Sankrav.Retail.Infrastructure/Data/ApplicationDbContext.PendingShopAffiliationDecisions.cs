using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    [DbFunction("pending_shop_affiliation_decisions", "public")]
    internal IQueryable<PendingShopAffiliationDecisionsResult> PendingShopAffiliationDecisions(
        Guid? argument0) => FromExpression(() => PendingShopAffiliationDecisions(argument0));
}
