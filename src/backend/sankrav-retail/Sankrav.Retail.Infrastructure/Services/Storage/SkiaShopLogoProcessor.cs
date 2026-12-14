using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Shops.InvoiceFormat;
using SkiaSharp;

namespace Sankrav.Retail.Infrastructure.Services.Storage;

public sealed class SkiaShopLogoProcessor : IShopLogoProcessor, IDisposable
{
    public const int MaxWidthPx = 512;
    public const int MaxHeightPx = 256;
    public const int MaxSourceDimensionPx = 4096;
    public const long MaxSourcePixels = 6_000_000;
    public const int MaxConcurrentDecodes = 2;

    private const int LossyQuality = 85;

    private readonly SemaphoreSlim _decodeGate = new(MaxConcurrentDecodes, MaxConcurrentDecodes);

    public async Task<ErrorOr<ProcessedShopLogo>> ProcessAsync(
        byte[] content,
        string validatedContentType,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(validatedContentType);

        using var inputStream = new MemoryStream(content, writable: false);
        using var codec = SKCodec.Create(inputStream);
        if (codec is null || !HasValidSourceDimensions(codec.Info))
        {
            return Errors.InvoiceFormatSettings.LogoUnsupportedFormat;
        }

        await _decodeGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return DecodeAndProcess(codec, validatedContentType);
        }
        finally
        {
            _decodeGate.Release();
        }
    }

    public void Dispose() => _decodeGate.Dispose();

    private static bool HasValidSourceDimensions(SKImageInfo info) =>
        info.Width > 0
        && info.Height > 0
        && info.Width <= MaxSourceDimensionPx
        && info.Height <= MaxSourceDimensionPx
        && (long)info.Width * info.Height <= MaxSourcePixels;

    private static ErrorOr<ProcessedShopLogo> DecodeAndProcess(SKCodec codec, string validatedContentType)
    {
        var decodeInfo = ResolveDecodeInfo(codec);
        using var decoded = SKBitmap.Decode(codec, decodeInfo);
        if (decoded is null || decoded.Width <= 0 || decoded.Height <= 0)
        {
            return Errors.InvoiceFormatSettings.LogoUnsupportedFormat;
        }

        using var oriented = ApplyOrientation(decoded, codec.EncodedOrigin);
        var source = oriented ?? decoded;

        var (targetWidth, targetHeight) = ComputeTargetDimensions(source.Width, source.Height);
        SKBitmap? resized = null;
        try
        {
            var outputBitmap = source;
            if (targetWidth != source.Width || targetHeight != source.Height)
            {
                var targetInfo = new SKImageInfo(targetWidth, targetHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
                resized = source.Resize(targetInfo, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                if (resized is null)
                {
                    return Errors.InvoiceFormatSettings.LogoUnsupportedFormat;
                }

                outputBitmap = resized;
            }

            var encoded = Encode(outputBitmap, validatedContentType);
            if (encoded is null || encoded.Length == 0 || encoded.Length > ShopLogoValidator.MaxLogoSizeBytes)
            {
                return Errors.InvoiceFormatSettings.LogoUnsupportedFormat;
            }

            return new ProcessedShopLogo(encoded, validatedContentType);
        }
        finally
        {
            resized?.Dispose();
        }
    }

    private static SKImageInfo ResolveDecodeInfo(SKCodec codec)
    {
        var info = codec.Info;
        var swapAxes = SwapsAxes(codec.EncodedOrigin);
        var orientedWidth = swapAxes ? info.Height : info.Width;
        var orientedHeight = swapAxes ? info.Width : info.Height;
        var (targetWidth, targetHeight) = ComputeTargetDimensions(orientedWidth, orientedHeight);

        if (targetWidth < orientedWidth || targetHeight < orientedHeight)
        {
            var desiredScale = (float)Math.Min((double)targetWidth / orientedWidth, (double)targetHeight / orientedHeight);
            var scaled = codec.GetScaledDimensions(desiredScale);
            var scaledOrientedWidth = swapAxes ? scaled.Height : scaled.Width;
            var scaledOrientedHeight = swapAxes ? scaled.Width : scaled.Height;
            if (scaled.Width > 0
                && scaled.Height > 0
                && scaled.Width <= info.Width
                && scaled.Height <= info.Height
                && scaledOrientedWidth >= targetWidth
                && scaledOrientedHeight >= targetHeight)
            {
                return new SKImageInfo(scaled.Width, scaled.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
            }
        }

        return new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
    }

    private static bool SwapsAxes(SKEncodedOrigin origin) =>
        origin is SKEncodedOrigin.LeftTop
            or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom
            or SKEncodedOrigin.LeftBottom;

    private static (int Width, int Height) ComputeTargetDimensions(int width, int height)
    {
        if (width <= MaxWidthPx && height <= MaxHeightPx)
        {
            return (width, height);
        }

        var scale = Math.Min((double)MaxWidthPx / width, (double)MaxHeightPx / height);
        var scaledWidth = Math.Max(1, (int)Math.Round(width * scale, MidpointRounding.AwayFromZero));
        var scaledHeight = Math.Max(1, (int)Math.Round(height * scale, MidpointRounding.AwayFromZero));
        return (Math.Min(scaledWidth, MaxWidthPx), Math.Min(scaledHeight, MaxHeightPx));
    }

    private static byte[]? Encode(SKBitmap bitmap, string contentType)
    {
        var (format, quality) = contentType switch
        {
            "image/jpeg" => (SKEncodedImageFormat.Jpeg, LossyQuality),
            "image/webp" => (SKEncodedImageFormat.Webp, LossyQuality),
            _ => (SKEncodedImageFormat.Png, 100),
        };

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, quality);
        return data?.ToArray();
    }

    private static SKBitmap? ApplyOrientation(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return null;
        }

        var swapAxes = SwapsAxes(origin);
        var width = swapAxes ? bitmap.Height : bitmap.Width;
        var height = swapAxes ? bitmap.Width : bitmap.Height;

        var rotated = new SKBitmap(width, height, bitmap.ColorType, bitmap.AlphaType);
        using var canvas = new SKCanvas(rotated);

        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Scale(-1, 1, width / 2f, 0);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.RotateDegrees(180, width / 2f, height / 2f);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Scale(1, -1, 0, height / 2f);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.Translate(0, 0);
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(width, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(width, height);
                canvas.RotateDegrees(270);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, height);
                canvas.RotateDegrees(270);
                break;
        }

        using var sourceImage = SKImage.FromBitmap(bitmap);
        canvas.DrawImage(sourceImage, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
        canvas.Flush();
        return rotated;
    }
}
