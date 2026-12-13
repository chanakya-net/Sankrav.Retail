using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("claim_refund", "public")]
    internal IQueryable<ClaimRefundResult> ClaimRefund(
        DateTimeOffset? argument0,
        Guid? argument1) => FromExpression(() => ClaimRefund(argument0, argument1));
}
