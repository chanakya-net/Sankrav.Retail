using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("billing_member_descriptors", "public")]
    internal IQueryable<BillingMemberDescriptorsResult> BillingMemberDescriptors(
        Guid? argument0,
        Guid? argument1) => FromExpression(() => BillingMemberDescriptors(argument0, argument1));
}
