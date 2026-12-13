using ErrorOr;
using Sankrav.Retail.Admin.Api.Billing;
using Sankrav.Retail.Admin.Api.Http;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Reporting;
using Sankrav.Retail.Shared.Contracts.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Admin.Api.Reporting;

/// <summary>
/// The merchant's order history lookup, delegated by the merchant API. The verified delegation proof must name this
/// account and bind this request's method, path and body before the bounded body is read and the lookup runs.
/// </summary>
[Route(MerchantBillingDelegationV1.AccountsPath + "/{account:guid}/lookups")]
[Authorize(Policy = CustomerBillingDelegation.DelegationPolicy)]
public sealed class CustomerBillingLookupController(IMessageBus bus) : ControllerBase
{
    [HttpPost("orders")]
    public async Task<IResult> ReadOrdersAsync([FromRoute] Guid account)
    {
        var ct = HttpContext.RequestAborted;
        Response.Headers.CacheControl = "no-store";
        var proof = HttpContext.Features.Get<VerifiedBillingDelegation>();
        if (proof?.AccountId != account || !MerchantDelegationRequest.MatchesBinding(
            Request,
            proof,
            BillingLookupsV1.History,
            HttpMethods.Post,
            BillingLookupsV1.Path(account)) ||
            await MerchantDelegationRequest.ReadBoundBodyAsync<MerchantOrderLookupV1>(

                Request,
                proof,
                BillingLookupsV1.MaxRequestBytes,
                ct) is not { } body)
        {
            return LicensingProblems.MerchantProblem(HttpContext, StatusCodes.Status401Unauthorized, Errors.Billing.DelegationInvalid);
        }

        var page = await bus.InvokeAsync<ErrorOr<BillingLookupPageV1>>(new ReadMerchantOrderLookupQuery(proof, body), ct);
        return page.IsError ? LicensingProblems.MerchantFailure(HttpContext, page.FirstError) : Results.Ok(page.Value);
    }
}
