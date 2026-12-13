using System.Globalization;
using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Parties;
using Sankrav.Retail.Application.Features.Shops.GstLookup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/shops/gst-lookup")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ShopGstLookupController(IMessageBus bus) : AuthenticatedControllerBase(bus)
{
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [SuspensionAtSource]
    [RateLimit(Limit = 5, PeriodInMinutes = 1, BackoffMinutes = 1, Subject = RateLimitSubject.Account, FailClosed = true)]
    public async Task<IActionResult> Lookup([FromBody] ShopGstLookupRequest request, CancellationToken ct)
    {
        if ((CheckAuth() ?? CheckSession()) is { } rejected)
        {
            return rejected;
        }

        var query = new PrepareShopGstLookup(request.Gstin, SessionClaims.TryRead(User));
        var result = await Bus.InvokeAsync<ErrorOr<ShopGstLookupResult>>(query, ct);
        return ToLookupActionResult(result);
    }
#pragma warning restore CA1062

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("/api/parties/gst-lookup")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [RateLimit(Limit = 5, PeriodInMinutes = 1, BackoffMinutes = 1, Subject = RateLimitSubject.Account, FailClosed = true)]
    public async Task<IActionResult> LookupParty([FromBody] PartyGstLookupRequest request, CancellationToken ct)
    {
        if ((CheckAuthAndShop() ?? CheckSession()) is { } rejected)
        {
            return rejected;
        }

        var query = new PreparePartyGstLookup(request.Gstin, request.PartyType, SessionClaims.TryRead(User));
        var result = await Bus.InvokeAsync<ErrorOr<ShopGstLookupResult>>(query, ct);
        return ToLookupActionResult(result);
    }
#pragma warning restore CA1062

    private IActionResult ToLookupActionResult(ErrorOr<ShopGstLookupResult> result)
    {
        if (result.IsError && result.FirstError == Errors.Shop.GstLookupUnavailable)
        {
            return result.FirstError.ToUnavailableResult();
        }

        return result.ToActionResult(ToLookupResponse);
    }

    private IActionResult ToLookupResponse(ShopGstLookupResult result)
    {
        if (result is not ShopGstLookupPending pending)
        {
            return Ok(result);
        }

        Response.Headers.RetryAfter = pending.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
        return Accepted(pending);
    }
}

public sealed record ShopGstLookupRequest(string? Gstin);

public sealed record PartyGstLookupRequest(string? Gstin, string? PartyType);
