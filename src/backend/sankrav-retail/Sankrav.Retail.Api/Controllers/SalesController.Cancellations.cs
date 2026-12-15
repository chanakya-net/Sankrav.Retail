using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Sales.DTOs;
using Sankrav.Retail.Application.Features.Sales.Services.Cancellations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Sankrav.Retail.Api.Controllers;

#pragma warning disable CA1506 // Preserve controller discovery, route metadata and response mapping.
public sealed partial class SalesController
#pragma warning restore CA1506
{
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on service.
    [HttpPost("{saleId:guid}/cancellation-preview")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.SourceCorrection)]
    public async Task<IActionResult> PreviewCancellation(Guid saleId, [FromServices] SaleCancellationService service, CancellationToken ct)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        return (await service.PreviewAsync(UserId!.Value, ActiveShopId!.Value, saleId, ct)).ToActionResult(Ok);
    }
#pragma warning restore CA1062
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on service.
    [HttpPost("{saleId:guid}/cancellations")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.SourceCorrection)]
    [SuspensionAtSource(CheckRecovery = true)]
    public async Task<IActionResult> CancelSale(
        Guid saleId,
        CancelSaleRequest request,
        [FromServices] SaleCancellationService service,
        CancellationToken ct)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await service.CancelAsync(UserId!.Value, ActiveShopId!.Value, saleId, request, ct);
        if (result.IsError && result.FirstError.Code == Errors.SaleCancellation.PostingDisabledCode)
        {
            return result.FirstError.ToUnavailableResult();
        }

        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062
}
