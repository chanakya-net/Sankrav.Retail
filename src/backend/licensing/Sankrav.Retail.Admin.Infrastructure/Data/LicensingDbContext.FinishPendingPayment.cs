using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("finish_pending_payment", "public")]
    internal static string? FinishPendingPaymentValue(
        Guid? argument0,
        DateTimeOffset? argument1,
        bool? argument2) => throw new InvalidOperationException("Use only in database queries.");

    // PostgreSQL void has no CLR materializer. Test it for NULL on the server so the existing function executes once.
    internal IQueryable<bool> FinishPendingPayment(
        Guid? argument0,
        DateTimeOffset? argument1,
        bool? argument2) =>
        FromExpression(
            SingleValueQuery
        .Select(() => FinishPendingPaymentValue(argument0, argument1, argument2) == null));
}
