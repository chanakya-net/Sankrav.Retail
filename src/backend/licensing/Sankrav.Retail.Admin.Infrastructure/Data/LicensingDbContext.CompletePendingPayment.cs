using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("complete_pending_payment", "public")]
    internal static string? CompletePendingPaymentValue() => throw new InvalidOperationException("Use only in database queries.");

    // PostgreSQL void has no CLR materializer. Test it for NULL on the server so the existing function executes once.
    internal IQueryable<bool> CompletePendingPayment() => FromExpression(SingleValueQuery
        .Select(() => CompletePendingPaymentValue() == null));
}
