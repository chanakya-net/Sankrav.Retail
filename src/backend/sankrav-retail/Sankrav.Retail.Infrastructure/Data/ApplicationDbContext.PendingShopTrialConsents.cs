using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    [DbFunction("pending_shop_trial_consents", "public")]
    internal IQueryable<PendingShopTrialConsentsResult> PendingShopTrialConsents(
        Guid? argument0) => FromExpression(() => PendingShopTrialConsents(argument0));
}
