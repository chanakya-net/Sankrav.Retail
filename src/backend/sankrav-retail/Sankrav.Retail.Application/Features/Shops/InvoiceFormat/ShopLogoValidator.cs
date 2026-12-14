using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public static class ShopLogoValidator
{
    public const int MaxLogoSizeBytes = 2 * 1024 * 1024;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly Dictionary<string, string> AllowedDeclaredMimeTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["image/png"] = "image/png",
            ["image/jpeg"] = "image/jpeg",
            ["image/jpg"] = "image/jpeg",
            ["image/webp"] = "image/webp",
        };

    public static ErrorOr<string> Validate(byte[]? content, string? declaredContentType)
    {
        if (content is null || content.Length == 0)
        {
            return Errors.InvoiceFormatSettings.LogoRequired;
        }

        if (content.Length > MaxLogoSizeBytes)
        {
            return Errors.InvoiceFormatSettings.LogoTooLarge;
        }

        var detected = DetectImageContentType(content);
        if (detected is null)
        {
            return Errors.InvoiceFormatSettings.LogoUnsupportedFormat;
        }

        if (!string.IsNullOrWhiteSpace(declaredContentType))
        {
            var trimmed = declaredContentType.Trim();
            if (!AllowedDeclaredMimeTypes.TryGetValue(trimmed, out var normalizedDeclared)
                || !string.Equals(normalizedDeclared, detected, StringComparison.Ordinal))
            {
                return Errors.InvoiceFormatSettings.LogoUnsupportedFormat;
            }
        }

        return detected;
    }

    private static string? DetectImageContentType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= PngSignature.Length && bytes[..PngSignature.Length].SequenceEqual(PngSignature))
        {
            return "image/png";
        }

        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return "image/jpeg";
        }

        if (bytes.Length >= 12
            && bytes[0] == (byte)'R'
            && bytes[1] == (byte)'I'
            && bytes[2] == (byte)'F'
            && bytes[3] == (byte)'F'
            && bytes[8] == (byte)'W'
            && bytes[9] == (byte)'E'
            && bytes[10] == (byte)'B'
            && bytes[11] == (byte)'P')
        {
            return "image/webp";
        }

        return null;
    }
}
