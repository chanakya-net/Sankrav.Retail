using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("claim_pending_payment", "public")]
    internal IQueryable<ClaimPendingPaymentResult> ClaimPendingPayment(
        DateTimeOffset? argument0,
        Guid? argument1) => FromExpression(() => ClaimPendingPayment(argument0, argument1));
}
