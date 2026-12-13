using Sankrav.Retail.Api.Filters.Audit;
using Sankrav.Retail.Application.Common.Audit;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Features.Billing;
using Sankrav.Retail.Shared.Contracts.V1;
using Microsoft.AspNetCore.Mvc;

namespace Sankrav.Retail.Api.Controllers;

public sealed partial class BillingController
{
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on service.
    [HttpGet(PaymentRoute + "/confirmations")]
    [HttpGet(PaymentRoute + "/confirmations/after/{after:guid}")]
    [LicenceAction(LicenceAction.Billing)]
    public async Task<IActionResult> ListConfirmations(Guid accountId, Guid orderId, Guid? after,
        [FromServices] IMerchantPaymentConfirmations service, CancellationToken ct) =>
        ReadCaller() is { } caller ? CheckoutResponse(
            await service.ListConfirmationsAsync(caller, accountId, orderId, after, ct)) : SessionInvalid();
#pragma warning restore CA1062

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on service.
    [HttpGet(PaymentRoute + "/confirmations/{id:guid}/document")]
    [RateLimit(Limit = 120, PeriodInMinutes = 60, BackoffMinutes = 5, FailClosed = true)]
    [LicenceAction(LicenceAction.Billing)]
    [AuditedRead(
        AuditActions.PaymentConfirmationDownloaded,
        "PaymentConfirmation",
        EntityIdRouteKey = "id",
        Scope = AuditReadScope.Account)]
    public async Task<IActionResult> DownloadConfirmation(Guid accountId, Guid orderId, Guid id,
        [FromServices] IMerchantPaymentConfirmations service, CancellationToken ct)
    {
        if (ReadCaller() is not { } caller)
        {
            return SessionInvalid();
        }

        var result = await service.DownloadConfirmationAsync(caller, accountId, orderId, id, ct);
        if (result.IsError)
        {
            return Failure(result.FirstError);
        }

        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value.Bytes, PaymentConfirmationsV1.MediaType, result.Value.FileName);
    }
#pragma warning restore CA1062
}
