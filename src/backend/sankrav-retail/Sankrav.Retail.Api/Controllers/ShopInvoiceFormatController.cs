using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Api.Filters.Audit;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Shops.InvoiceFormat;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/shops/{shopId:guid}/invoice-format")]
[Authorize]
public sealed class ShopInvoiceFormatController(IMessageBus bus) : AuthenticatedControllerBase(bus)
{
    private const long MaxMultipartBodyBytes = 3 * 1024 * 1024;

    [HttpGet]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> Get(Guid shopId, CancellationToken cancellationToken)
    {
        var auth = CheckAuth();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr.ErrorOr<ShopInvoiceFormatSettingsDto>>(
            new GetShopInvoiceFormatQuery(shopId, UserId!.Value, SessionClaims.TryRead(User)),
            cancellationToken);
        return result.ToActionResult(Ok);
    }

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPut]
    [Authorize(Policy = "OwnerOnly")]
    [LicenceAction(LicenceAction.BasicShopSetup)]
    [SuspensionAtSource]
    public async Task<IActionResult> Update(
        Guid shopId,
        [FromBody] UpdateShopInvoiceFormatRequest request,
        CancellationToken cancellationToken)
    {
        var auth = CheckAuth();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr.ErrorOr<ShopInvoiceFormatSettingsDto>>(
            new UpdateShopInvoiceFormatCommand(
                shopId,
                UserId!.Value,
                request.Template,
                request.AccentColor,
                request.ThermalWidthMm,
                request.ShowLogo,
                request.LogoSize,
                request.LogoAlignment,
                request.ThermalMonochromeLogo,
                request.ShowHsnSummary,
                request.ShowBuyerDetails,
                request.ShowPaymentDetails,
                request.ShowSignatory,
                request.ShopTagline,
                request.UpiId,
                request.FooterNote,
                request.ExpectedVersion,
                request.NormalTemplate,
                request.ThermalTemplate,
                request.DefaultPrintMode)
            {
                Session = SessionClaims.TryRead(User),
            },
            cancellationToken);
        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062

    [HttpGet("logo")]
    [LicenceAction(LicenceAction.History)]
    [NotAuditedRead("Shop logo image rendered on invoices and receipts is a non-sensitive visual branding asset, not a data export.")]
    public async Task<IActionResult> GetLogo(Guid shopId, CancellationToken cancellationToken)
    {
        var auth = CheckAuth();
        if (auth is not null)
        {
            return auth;
        }

        var ifNoneMatch = Request.Headers.IfNoneMatch.ToString();
        var result = await Bus.InvokeAsync<ErrorOr.ErrorOr<ShopLogoFileResult>>(
            new GetShopLogoQuery(shopId, UserId!.Value, SessionClaims.TryRead(User), ifNoneMatch),
            cancellationToken);
        if (result.IsError)
        {
            return result.Errors.ToProblemResult();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        Response.Headers.ETag = result.Value.ETag;
        Response.Headers.Vary = "Authorization";
        if (result.Value.NotModified)
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        return File(result.Value.File!.Content, result.Value.ContentType);
    }

    [HttpPost("logo")]
    [Authorize(Policy = "OwnerOnly")]
    [LicenceAction(LicenceAction.BasicShopSetup)]
    [SuspensionAtSource]
    [RateLimit(Limit = 10, PeriodInMinutes = 15, BackoffMinutes = 15)]
    [RequestSizeLimit(MaxMultipartBodyBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxMultipartBodyBytes)]
    public async Task<IActionResult> UploadLogo(
        Guid shopId,
        IFormFile? file,
        [FromForm] int? expectedVersion,
        CancellationToken cancellationToken)
    {
        var auth = CheckAuth();
        if (auth is not null)
        {
            return auth;
        }

        if (file is null || file.Length == 0)
        {
            return new List<ErrorOr.Error> { Errors.InvoiceFormatSettings.LogoRequired }.ToProblemResult();
        }

        if (file.Length > ShopLogoValidator.MaxLogoSizeBytes)
        {
            return new List<ErrorOr.Error> { Errors.InvoiceFormatSettings.LogoTooLarge }.ToProblemResult();
        }

        var bytes = await ReadBoundedBytesAsync(file, ShopLogoValidator.MaxLogoSizeBytes + 1, cancellationToken);
        if (bytes.Length > ShopLogoValidator.MaxLogoSizeBytes)
        {
            return new List<ErrorOr.Error> { Errors.InvoiceFormatSettings.LogoTooLarge }.ToProblemResult();
        }

        var result = await Bus.InvokeAsync<ErrorOr.ErrorOr<ShopInvoiceFormatSettingsDto>>(
            new UploadShopLogoCommand(
                shopId,
                UserId!.Value,
                bytes,
                file.ContentType,
                expectedVersion)
            {
                Session = SessionClaims.TryRead(User),
            },
            cancellationToken);
        return result.ToActionResult(Ok);
    }

    [HttpDelete("logo")]
    [Authorize(Policy = "OwnerOnly")]
    [LicenceAction(LicenceAction.BasicShopSetup)]
    [SuspensionAtSource]
    public async Task<IActionResult> RemoveLogo(
        Guid shopId,
        [FromQuery] int? expectedVersion,
        CancellationToken cancellationToken)
    {
        var auth = CheckAuth();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr.ErrorOr<ShopInvoiceFormatSettingsDto>>(
            new RemoveShopLogoCommand(shopId, UserId!.Value, expectedVersion)
            {
                Session = SessionClaims.TryRead(User),
            },
            cancellationToken);
        return result.ToActionResult(Ok);
    }

    private static async Task<byte[]> ReadBoundedBytesAsync(
        IFormFile file,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream((int)Math.Min(file.Length, maxBytes));
        var chunk = new byte[16 * 1024];
        var total = 0;

        while (total < maxBytes)
        {
            var read = await stream.ReadAsync(
                chunk.AsMemory(0, Math.Min(chunk.Length, maxBytes - total)),
                cancellationToken);
            if (read == 0)
            {
                break;
            }

            buffer.Write(chunk, 0, read);
            total += read;
        }

        return buffer.ToArray();
    }
}

public sealed record UpdateShopInvoiceFormatRequest(
    string Template,
    string AccentColor,
    int ThermalWidthMm,
    bool ShowLogo,
    string LogoSize,
    string LogoAlignment,
    bool ThermalMonochromeLogo,
    bool ShowHsnSummary,
    bool ShowBuyerDetails,
    bool ShowPaymentDetails,
    bool ShowSignatory,
    string? ShopTagline,
    string? UpiId,
    string? FooterNote,
    int ExpectedVersion,
    string? NormalTemplate = null,
    string? ThermalTemplate = null,
    string? DefaultPrintMode = null);
