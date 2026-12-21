using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sankrav.Retail.Admin.Application.BillingAccounts;
using Wolverine;
using Sankrav.Retail.Admin.Infrastructure.Entitlements;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Http;

namespace Sankrav.Retail.Admin.Api.Entitlements;

[AllowAnonymous]
[Route(AccountOwnershipV1.Path)]
public sealed class AccountOwnershipController(
    LicensingEntitlementTransport transport,
    IMessageBus bus) : ControllerBase
{
    [HttpPost]
    public async Task<IResult> InspectAsync()
    {
        const string path = AccountOwnershipV1.Path;
        if (await PrivateIntegrationRequest.ReadAsync(HttpContext, path, 512) is not { } request
            || transport.Verify(path, request.Token, request.Body) is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            var query = JsonSerializer.Deserialize<AccountOwnershipV1>(request.Body, EntitlementSnapshotsV1.Json);
            if (query == null || query.MerchantUserId == Guid.Empty)
            {
                return Results.BadRequest();
            }

            var result = await bus.InvokeAsync<AccountOwnershipResultV1>(
                new ReadBillingOwnershipQuery(query.MerchantUserId),
                HttpContext.RequestAborted);
            return Results.Json(result, EntitlementSnapshotsV1.Json);
        }
        catch (JsonException)
        {
            return Results.BadRequest();
        }
    }
}
