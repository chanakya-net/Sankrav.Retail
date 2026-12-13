using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    [DbFunction("pending_shop_enforcement_activations", "public")]
    internal IQueryable<PendingShopEnforcementActivationsResult> PendingShopEnforcementActivations() => FromExpression(
        () => PendingShopEnforcementActivations());
}
