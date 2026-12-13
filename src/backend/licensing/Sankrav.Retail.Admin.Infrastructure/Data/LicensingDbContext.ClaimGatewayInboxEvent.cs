using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("claim_gateway_inbox_event", "public")]
    internal IQueryable<ClaimGatewayInboxEventResult> ClaimGatewayInboxEvent(
        DateTimeOffset? argument0,
        Guid? argument1) => FromExpression(() => ClaimGatewayInboxEvent(argument0, argument1));
}
