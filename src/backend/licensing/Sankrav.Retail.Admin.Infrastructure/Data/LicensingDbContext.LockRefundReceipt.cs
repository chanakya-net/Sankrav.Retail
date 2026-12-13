using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("lock_refund_receipt", "public")]
    internal static string? LockRefundReceiptValue(
        Guid? argument0) => throw new InvalidOperationException("Use only in database queries.");

    // PostgreSQL void has no CLR materializer. Test it for NULL on the server so the existing function executes once.
    internal IQueryable<bool> LockRefundReceipt(
        Guid? argument0) =>
        FromExpression(SingleValueQuery
        .Select(() => LockRefundReceiptValue(argument0) == null));
}
