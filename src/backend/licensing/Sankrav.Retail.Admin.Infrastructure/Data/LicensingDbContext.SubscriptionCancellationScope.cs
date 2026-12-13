using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("subscription_cancellation_scope", "public")]
    internal IQueryable<SubscriptionCancellationScopeResult> SubscriptionCancellationScope(
        Guid? argument0,
        Guid? argument1) => FromExpression(() => SubscriptionCancellationScope(argument0, argument1));
}
