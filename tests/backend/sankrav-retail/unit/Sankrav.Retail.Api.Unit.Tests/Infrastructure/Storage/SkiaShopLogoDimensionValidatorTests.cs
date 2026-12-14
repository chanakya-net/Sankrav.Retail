using System.Buffers.Binary;
using System.IO.Compression;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Shops.InvoiceFormat;
using Sankrav.Retail.Infrastructure.Services.Storage;
using SkiaSharp;

namespace Sankrav.Retail.Api.Unit.Tests.Infrastructure.Storage;

public sealed class SkiaShopLogoDimensionValidatorTests
{
    private static SkiaShopLogoDimensionValidator CreateSut() => new();

    [Fact]
    public void ValidateDimensions_AcceptsExact512By256Image()
    {
        var input = CreateEncodedImage(512, 256, SKEncodedImageFormat.Png);

        var result = CreateSut().ValidateDimensions(input);

        Assert.False(result.IsError);
    }

    [Fact]
    public void ValidateDimensions_RejectsWidthExceeding512()
    {
        var input = CreateEncodedImage(513, 256, SKEncodedImageFormat.Png);

        var result = CreateSut().ValidateDimensions(input);

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoDimensionsTooLarge.Code, result.FirstError.Code);
    }

    [Fact]
    public void ValidateDimensions_RejectsHeightExceeding256()
    {
        var input = CreateEncodedImage(512, 257, SKEncodedImageFormat.Png);

        var result = CreateSut().ValidateDimensions(input);

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoDimensionsTooLarge.Code, result.FirstError.Code);
    }

    [Fact]
    public void ValidateDimensions_RejectsReal5600By5600PngUnder190Kb()
    {
        var input = CreateSolidGrayscalePng(5600, 5600);
        Assert.True(input.Length < ShopLogoValidator.MaxLogoSizeBytes);
        using (var probeStream = new MemoryStream(input, writable: false))
        using (var probeCodec = SKCodec.Create(probeStream))
        {
            Assert.NotNull(probeCodec);
            Assert.Equal(5600, probeCodec.Info.Width);
            Assert.Equal(5600, probeCodec.Info.Height);
        }

        var result = CreateSut().ValidateDimensions(input);

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoDimensionsTooLarge.Code, result.FirstError.Code);
    }

    [Fact]
    public void ValidateDimensions_RejectsUnreadableHeader()
    {
        byte[] corruptPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0xDE, 0xAD, 0xBE, 0xEF];

        var result = CreateSut().ValidateDimensions(corruptPng);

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

    private static byte[] CreateSolidGrayscalePng(int width, int height)
    {
        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 1; // 1-bit depth
        ihdr[9] = 0; // grayscale
        WriteChunk(output, "IHDR"u8, ihdr);

        var rowLength = 1 + ((width + 7) / 8); // filter byte (0) + packed 1-bit scanline
        var zeroRow = new byte[rowLength];
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            for (var y = 0; y < height; y++)
            {
                zlib.Write(zeroRow);
            }
        }

        WriteChunk(output, "IDAT"u8, compressed.ToArray());
        WriteChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> lengthBytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lengthBytes, data.Length);
        stream.Write(lengthBytes);
        stream.Write(type);
        stream.Write(data);

        var crc = ComputeCrc32(type, data);
        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        stream.Write(crcBytes);
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFF_FFFF;
        crc = UpdateCrc32(crc, type);
        crc = UpdateCrc32(crc, data);
        return ~crc;
    }

    private static uint UpdateCrc32(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB8_8320 : crc >> 1;
            }
        }

        return crc;
    }
}
