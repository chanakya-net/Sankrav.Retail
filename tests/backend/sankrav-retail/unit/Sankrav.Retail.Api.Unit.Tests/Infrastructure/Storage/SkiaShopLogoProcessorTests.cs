using System.Buffers.Binary;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Infrastructure.Services.Storage;
using SkiaSharp;

namespace Sankrav.Retail.Api.Unit.Tests.Infrastructure.Storage;

public sealed class SkiaShopLogoProcessorTests
{
    private static SkiaShopLogoProcessor CreateSut() => new();

    [Fact]
    public async Task ProcessAsync_ResizesOversizedPngPreservingAspectRatio()
    {
        var input = CreateEncodedImage(1200, 600, SKEncodedImageFormat.Png);
        using var sut = CreateSut();

        var result = await sut.ProcessAsync(input, "image/png");

        Assert.False(result.IsError);
        Assert.Equal("image/png", result.Value.ContentType);
        using var decoded = SKBitmap.Decode(result.Value.Content);
        Assert.NotNull(decoded);
        Assert.Equal(SkiaShopLogoProcessor.MaxWidthPx, decoded.Width);
        Assert.Equal(SkiaShopLogoProcessor.MaxHeightPx, decoded.Height);
    }

    [Fact]
    public async Task ProcessAsync_PreservesDimensionsWhenAlreadyWithinBounds()
    {
        var input = CreateEncodedImage(180, 90, SKEncodedImageFormat.Jpeg);
        using var sut = CreateSut();

        var result = await sut.ProcessAsync(input, "image/jpeg");

        Assert.False(result.IsError);
        Assert.Equal("image/jpeg", result.Value.ContentType);
        using var decoded = SKBitmap.Decode(result.Value.Content);
        Assert.NotNull(decoded);
        Assert.Equal(180, decoded.Width);
        Assert.Equal(90, decoded.Height);
    }

    [Fact]
    public async Task ProcessAsync_ResizesOversizedTallWebPWithinMaxHeight()
    {
        var input = CreateEncodedImage(400, 1000, SKEncodedImageFormat.Webp);
        using var sut = CreateSut();

        var result = await sut.ProcessAsync(input, "image/webp");

        Assert.False(result.IsError);
        Assert.Equal("image/webp", result.Value.ContentType);
        using var decoded = SKBitmap.Decode(result.Value.Content);
        Assert.NotNull(decoded);
        Assert.True(decoded.Width <= SkiaShopLogoProcessor.MaxWidthPx);
        Assert.Equal(SkiaShopLogoProcessor.MaxHeightPx, decoded.Height);
    }

    [Fact]
    public async Task ProcessAsync_RejectsCorruptImageBytes()
    {
        byte[] corruptPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0xDE, 0xAD, 0xBE, 0xEF];
        using var sut = CreateSut();

        var result = await sut.ProcessAsync(corruptPng, "image/png");

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoUnsupportedFormat.Code, result.FirstError.Code);
    }

    [Fact]
    public async Task ProcessAsync_RejectsImagesExceedingPixelBudgetBeforeDecoding()
    {
        // Patch the IHDR dimensions of a valid tiny PNG to 3000x3000 (9 MP > 6 MP limit).
        // SKCodec reads dimensions from IHDR alone, so this exercises the header guard without allocating 9 MP.
        var pngWithHugeHeader = CreateEncodedImage(4, 4, SKEncodedImageFormat.Png);
        BinaryPrimitives.WriteInt32BigEndian(pngWithHugeHeader.AsSpan(16, 4), 3000);
        BinaryPrimitives.WriteInt32BigEndian(pngWithHugeHeader.AsSpan(20, 4), 3000);
        using var sut = CreateSut();

        var result = await sut.ProcessAsync(pngWithHugeHeader, "image/png");

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoUnsupportedFormat.Code, result.FirstError.Code);
    }

    [Fact]
    public async Task ProcessAsync_HandlesConcurrentUploadsSafely()
    {
        var input = CreateEncodedImage(1024, 512, SKEncodedImageFormat.Png);
        using var sut = CreateSut();

        var results = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => sut.ProcessAsync(input, "image/png")));

        Assert.All(results, result =>
        {
            Assert.False(result.IsError);
            using var decoded = SKBitmap.Decode(result.Value.Content);
            Assert.NotNull(decoded);
            Assert.Equal(SkiaShopLogoProcessor.MaxWidthPx, decoded.Width);
            Assert.Equal(SkiaShopLogoProcessor.MaxHeightPx, decoded.Height);
        });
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
