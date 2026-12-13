using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

#pragma warning disable IB1004 // Keep the database function signature and parameter order.
    [DbFunction("receive_gateway_inbox_event", "public")]
    internal static bool? ReceiveGatewayInboxEventValue(
        Guid? argument0,
        string? argument1,
        string? argument2,
        string? argument3,
        string? argument4,
        string? argument5,
        string? argument6,
        string? argument7,
        string? argument8,
        byte[]? argument9,
        byte[]? argument10,
        DateTimeOffset? argument11) => throw new InvalidOperationException("Use only in database queries.");
#pragma warning restore IB1004

#pragma warning disable IB1004 // Keep the database function signature and parameter order.
    internal IQueryable<ReceiveGatewayInboxEventResult> ReceiveGatewayInboxEvent(
        Guid? argument0,
        string? argument1,
        string? argument2,
        string? argument3,
        string? argument4,
        string? argument5,
        string? argument6,
        string? argument7,
        string? argument8,
        byte[]? argument9,
        byte[]? argument10,
        DateTimeOffset? argument11) =>
#pragma warning restore IB1004
        FromExpression(
            SingleValueQuery
        .Select(
            () => new ReceiveGatewayInboxEventResult
            {
                Value = ReceiveGatewayInboxEventValue(
            argument0,
            argument1,
            argument2,
            argument3,
            argument4,
            argument5,
            argument6,
            argument7,
            argument8,
            argument9,
            argument10,
            argument11)
            }));
}
