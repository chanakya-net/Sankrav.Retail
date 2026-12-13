using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("lock_gateway_inbox_event", "public")]
    internal static bool? LockGatewayInboxEventValue(
        Guid? argument0,
        Guid? argument1,
        DateTimeOffset? argument2) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<LockGatewayInboxEventResult> LockGatewayInboxEvent(
        Guid? argument0,
        Guid? argument1,
        DateTimeOffset? argument2) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new LockGatewayInboxEventResult
            {
                Value = LockGatewayInboxEventValue(argument0, argument1, argument2)
            }));
}
