using System.IdentityModel.Tokens.Jwt;
using System.Reflection;
using System.Security.Claims;
using ErrorOr;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Sankrav.Retail.Api.Controllers;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Storage;
using Sankrav.Retail.Application.Features.Shops.InvoiceFormat;
using Sankrav.Retail.Domain.Entities;
using Wolverine;

namespace Sankrav.Retail.Api.Unit.Tests.Controllers;

public sealed class ShopInvoiceFormatControllerTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();

    private ShopInvoiceFormatController CreateSut(Guid? userId = null, string? ifNoneMatch = null)
    {
        var controller = new ShopInvoiceFormatController(_bus);
        var httpContext = new DefaultHttpContext();
        if (userId is { } id)
        {
            httpContext.User = new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, id.ToString())], "Test"));
        }

        if (!string.IsNullOrEmpty(ifNoneMatch))
        {
            httpContext.Request.Headers.IfNoneMatch = ifNoneMatch;
        }

        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        return controller;
    }

    [Fact]
    public void UploadLogo_HasTightEndpointRateLimitAndRequestSizeLimit()
    {
        var method = typeof(ShopInvoiceFormatController).GetMethod(nameof(ShopInvoiceFormatController.UploadLogo));
        var rateLimit = method?.GetCustomAttribute<RateLimitAttribute>();
        IRequestSizeLimitMetadata? sizeLimit = method?.GetCustomAttribute<RequestSizeLimitAttribute>();

        Assert.NotNull(rateLimit);
        Assert.Equal(10, rateLimit.Limit);
        Assert.Equal(15, rateLimit.PeriodInMinutes);
        Assert.Equal(15, rateLimit.BackoffMinutes);
        Assert.NotNull(sizeLimit);
        Assert.Equal(256 * 1024, sizeLimit.MaxRequestBodySize);
    }

    [Fact]
    public async Task UploadLogo_WhenFileExceeds190Kb_ReturnsValidationProblemWithoutInvokingBus()
    {
        var controller = CreateSut(Guid.NewGuid());
        var oversized = new byte[ShopLogoValidator.MaxLogoSizeBytes + 1];
        await using var stream = new MemoryStream(oversized);
        IFormFile file = new FormFile(stream, 0, oversized.Length, "file", "logo.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png",
        };

        var result = await controller.UploadLogo(Guid.NewGuid(), file, 0, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, objectResult.StatusCode);
        await _bus.DidNotReceive().InvokeAsync<ErrorOr<ShopInvoiceFormatSettingsDto>>(
            Arg.Any<object>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetLogo_ReturnsFileWithSecurityAndETagHeaders()
    {
        var userId = Guid.NewGuid();
        var shopId = Guid.NewGuid();
        var controller = CreateSut(userId);
        await using var stream = new MemoryStream([0x89, 0x50, 0x4E, 0x47]);
        await using var readResult = new TenantFileReadResult(stream, "image/png", stream.Length);
        var payload = new ShopLogoFileResult(readResult, "image/png", "\"etag-123\"");
        _bus.InvokeAsync<ErrorOr<ShopLogoFileResult>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<ShopLogoFileResult>>(payload));

        var result = await controller.GetLogo(shopId, CancellationToken.None);

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Equal("image/png", file.ContentType);
        Assert.Equal("nosniff", controller.Response.Headers.XContentTypeOptions.ToString());
        Assert.Equal("default-src 'none'; sandbox", controller.Response.Headers.ContentSecurityPolicy.ToString());
        Assert.Equal("\"etag-123\"", controller.Response.Headers.ETag.ToString());
        Assert.Equal("Authorization", controller.Response.Headers.Vary.ToString());
    }

    [Fact]
    public async Task GetLogo_WhenNotModified_Returns304WithETag()
    {
        var userId = Guid.NewGuid();
        var shopId = Guid.NewGuid();
        var controller = CreateSut(userId, ifNoneMatch: "\"etag-123\"");
        var payload = new ShopLogoFileResult(null, "image/png", "\"etag-123\"", NotModified: true);
        _bus.InvokeAsync<ErrorOr<ShopLogoFileResult>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<ShopLogoFileResult>>(payload));

        var result = await controller.GetLogo(shopId, CancellationToken.None);

        var status = Assert.IsType<StatusCodeResult>(result);
        Assert.Equal(StatusCodes.Status304NotModified, status.StatusCode);
        Assert.Equal("\"etag-123\"", controller.Response.Headers.ETag.ToString());
        await _bus.Received(1).InvokeAsync<ErrorOr<ShopLogoFileResult>>(
            Arg.Is<GetShopLogoQuery>(q => q.ShopId == shopId && q.IfNoneMatch == "\"etag-123\""),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadLogo_WhenEmptyFile_ReturnsValidationProblemWithoutInvokingBus()
    {
        var controller = CreateSut(Guid.NewGuid());
        await using var empty = new MemoryStream();
        IFormFile file = new FormFile(empty, 0, 0, "file", "logo.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png",
        };

        var result = await controller.UploadLogo(Guid.NewGuid(), file, 0, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, objectResult.StatusCode);
        await _bus.DidNotReceive().InvokeAsync<ErrorOr<ShopInvoiceFormatSettingsDto>>(
            Arg.Any<object>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadLogo_WhenValidFile_DispatchesCommandAndReturnsOk()
    {
        var userId = Guid.NewGuid();
        var shopId = Guid.NewGuid();
        var controller = CreateSut(userId);
        byte[] content = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        await using var stream = new MemoryStream(content);
        IFormFile file = new FormFile(stream, 0, content.Length, "file", "logo.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png",
        };
        var dto = ShopInvoiceFormatSettingsDto.From(shopId, ShopInvoiceFormatSettings.Create(shopId));
        _bus.InvokeAsync<ErrorOr<ShopInvoiceFormatSettingsDto>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<ShopInvoiceFormatSettingsDto>>(dto));

        var result = await controller.UploadLogo(shopId, file, 1, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(dto, ok.Value);
        await _bus.Received(1).InvokeAsync<ErrorOr<ShopInvoiceFormatSettingsDto>>(
            Arg.Is<UploadShopLogoCommand>(c =>
                c.ShopId == shopId
                && c.ActorUserId == userId
                && c.ExpectedVersion == 1
                && c.DeclaredContentType == "image/png"
                && c.Content.SequenceEqual(content)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveLogo_DispatchesCommandAndReturnsOk()
    {
        var userId = Guid.NewGuid();
        var shopId = Guid.NewGuid();
        var controller = CreateSut(userId);
        var dto = ShopInvoiceFormatSettingsDto.From(shopId, ShopInvoiceFormatSettings.Create(shopId));
        _bus.InvokeAsync<ErrorOr<ShopInvoiceFormatSettingsDto>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<ShopInvoiceFormatSettingsDto>>(dto));

        var result = await controller.RemoveLogo(shopId, 2, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(dto, ok.Value);
        await _bus.Received(1).InvokeAsync<ErrorOr<ShopInvoiceFormatSettingsDto>>(
            Arg.Is<RemoveShopLogoCommand>(c => c.ShopId == shopId && c.ActorUserId == userId && c.ExpectedVersion == 2),
            Arg.Any<CancellationToken>());
    }
}
