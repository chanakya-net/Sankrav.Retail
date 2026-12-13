using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("billing_removed_member_actor", "public")]
    internal static Guid? BillingRemovedMemberActorValue(
        Guid? argument0) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<BillingRemovedMemberActorResult> BillingRemovedMemberActor(
        Guid? argument0) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new BillingRemovedMemberActorResult
            {
                Value = BillingRemovedMemberActorValue(argument0)
            }));
}
