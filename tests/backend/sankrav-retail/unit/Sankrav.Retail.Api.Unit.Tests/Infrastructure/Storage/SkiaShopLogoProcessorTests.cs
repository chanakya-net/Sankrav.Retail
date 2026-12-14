using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Infrastructure.Services.Storage;
using SkiaSharp;

namespace Sankrav.Retail.Api.Unit.Tests.Infrastructure.Storage;

public sealed class SkiaShopLogoProcessorTests
{
    private static SkiaShopLogoProcessor CreateSut() => new();

    [Fact]
    public void Process_ResizesOversizedPngPreservingAspectRatio()
    {
        var input = CreateEncodedImage(1200, 600, SKEncodedImageFormat.Png);

        var result = CreateSut().Process(input, "image/png");

        Assert.False(result.IsError);
        Assert.Equal("image/png", result.Value.ContentType);
        using var decoded = SKBitmap.Decode(result.Value.Content);
        Assert.NotNull(decoded);
        Assert.Equal(SkiaShopLogoProcessor.MaxWidthPx, decoded.Width);
        Assert.Equal(SkiaShopLogoProcessor.MaxHeightPx, decoded.Height);
    }

    [Fact]
    public void Process_PreservesDimensionsWhenAlreadyWithinBounds()
    {
        var input = CreateEncodedImage(180, 90, SKEncodedImageFormat.Jpeg);

        var result = CreateSut().Process(input, "image/jpeg");

        Assert.False(result.IsError);
        Assert.Equal("image/jpeg", result.Value.ContentType);
        using var decoded = SKBitmap.Decode(result.Value.Content);
        Assert.NotNull(decoded);
        Assert.Equal(180, decoded.Width);
        Assert.Equal(90, decoded.Height);
    }

    [Fact]
    public void Process_ResizesOversizedTallWebPWithinMaxHeight()
    {
        var input = CreateEncodedImage(400, 1000, SKEncodedImageFormat.Webp);

        var result = CreateSut().Process(input, "image/webp");

        Assert.False(result.IsError);
        Assert.Equal("image/webp", result.Value.ContentType);
        using var decoded = SKBitmap.Decode(result.Value.Content);
        Assert.NotNull(decoded);
        Assert.True(decoded.Width <= SkiaShopLogoProcessor.MaxWidthPx);
        Assert.Equal(SkiaShopLogoProcessor.MaxHeightPx, decoded.Height);
    }

    [Fact]
    public void Process_RejectsCorruptImageBytes()
    {
        byte[] corruptPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0xDE, 0xAD, 0xBE, 0xEF];

        var result = CreateSut().Process(corruptPng, "image/png");

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoUnsupportedFormat.Code, result.FirstError.Code);
    }

    private static byte[] CreateEncodedImage(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.DarkOrange);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }
}
