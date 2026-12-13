using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("start_refund_send", "public")]
    internal static bool? StartRefundSendValue(
        Guid? argument0,
        DateTimeOffset? argument1) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<StartRefundSendResult> StartRefundSend(
        Guid? argument0,
        DateTimeOffset? argument1) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new StartRefundSendResult
            {
                Value = StartRefundSendValue(argument0, argument1)
            }));
}
