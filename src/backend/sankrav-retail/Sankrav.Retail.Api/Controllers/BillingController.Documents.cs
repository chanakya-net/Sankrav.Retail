using Sankrav.Retail.Api.Filters.Audit;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Audit;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Billing;
using Sankrav.Retail.Shared.Contracts.V1;
using Microsoft.AspNetCore.Mvc;

namespace Sankrav.Retail.Api.Controllers;

public sealed partial class BillingController
{
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on service.
    [HttpGet(OrdersRoute + "/{orderId:guid}/billing-documents")]
    [LicenceAction(LicenceAction.Billing)]
    public async Task<IActionResult> ListBillingDocuments(Guid accountId, Guid orderId,
        [FromServices] IMerchantBillingDocuments service, CancellationToken ct)
    {
        if (ReadCaller() is not { } caller)
        {
            return SessionInvalid();
        }

        Response.Headers.CacheControl = "no-store";
        return CheckoutResponse(await service.ListDocumentsAsync(caller, accountId, orderId, ct));
    }
#pragma warning restore CA1062

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on service.
    [HttpGet(OrdersRoute + "/{orderId:guid}/billing-documents/before/{beforeVersion:int}")]
    [LicenceAction(LicenceAction.Billing)]
    public async Task<IActionResult> ListBillingDocumentsBefore(Guid accountId, Guid orderId, int beforeVersion,
        [FromServices] IMerchantBillingDocuments service, CancellationToken ct)
    {
        if (ReadCaller() is not { } caller)
        {
            return SessionInvalid();
        }

        Response.Headers.CacheControl = "no-store";
        return CheckoutResponse(await service.ListDocumentsAsync(caller, accountId, orderId, ct, beforeVersion));
    }
#pragma warning restore CA1062

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on service.
    [HttpGet(OrdersRoute + "/{orderId:guid}/billing-documents/{versionId:guid}/content")]
    [RateLimit(Limit = 60, PeriodInMinutes = 60, BackoffMinutes = 5, FailClosed = true)]
    [LicenceAction(LicenceAction.Billing)]
    [AuditedRead(
        AuditActions.BillingDocumentDownloaded,
        "BillingDocument",
        EntityIdRouteKey = "versionId",
        Scope = AuditReadScope.Account)]
    public async Task<IActionResult> DownloadBillingDocument(Guid accountId, Guid orderId, Guid versionId,
        [FromServices] IMerchantBillingDocuments service, CancellationToken ct)
    {
        if (ReadCaller() is not { } caller)
        {
            return SessionInvalid();
        }

        var result = await service.DownloadDocumentAsync(caller, accountId, orderId, versionId, ct);
        if (result.IsError)
        {
            return Failure(result.FirstError);
        }

        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        return File(result.Value.Bytes, BillingDocumentsV1.MediaType, result.Value.FileName);
    }
#pragma warning restore CA1062
}
