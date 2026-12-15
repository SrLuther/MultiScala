using System.Buffers.Binary;
using System.IO.Compression;

namespace MultiScala.Infrastructure.Pdf;

internal sealed record PdfRasterImage(int Width, int Height, byte[] CompressedRgb);

/// <summary>Decodes non-interlaced 8-bit PNGs into an opaque RGB stream for PDF FlateDecode.</summary>
internal static class PdfPngImage
{
    private static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];

    public static PdfRasterImage Decode(ReadOnlySpan<byte> png)
    {
        if (png.Length is < 33 or > 8 * 1024 * 1024 || !png[..8].SequenceEqual(Signature))
            throw new ArgumentException("The company logo must be a valid PNG no larger than 8 MB.", nameof(png));
        var offset = 8;
        int width = 0, height = 0, bitDepth = 0, colorType = -1, interlace = -1;
        byte[]? palette = null;
        byte[]? paletteAlpha = null;
        using var idat = new MemoryStream();
        while (offset + 12 <= png.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.Slice(offset, 4));
            offset += 4;
            if (length < 0 || offset + 4L + length + 4 > png.Length) throw new ArgumentException("The company logo PNG contains an invalid chunk.", nameof(png));
            var kind = System.Text.Encoding.ASCII.GetString(png.Slice(offset, 4));
            offset += 4;
            var data = png.Slice(offset, length);
            offset += length + 4; // Skip chunk data and CRC; stream decompression plus exact dimensions validate the payload.
            switch (kind)
            {
                case "IHDR":
                    if (length != 13) throw new ArgumentException("The company logo PNG header is invalid.", nameof(png));
                    width = BinaryPrimitives.ReadInt32BigEndian(data[..4]);
                    height = BinaryPrimitives.ReadInt32BigEndian(data.Slice(4, 4));
                    bitDepth = data[8];
                    colorType = data[9];
                    interlace = data[12];
                    break;
                case "PLTE": palette = data.ToArray(); break;
                case "tRNS": paletteAlpha = data.ToArray(); break;
                case "IDAT": idat.Write(data); break;
                case "IEND": offset = png.Length; break;
            }
        }
        if (width <= 0 || height <= 0 || width > 4096 || height > 4096 || (long)width * height > 4_000_000 || interlace != 0)
            throw new ArgumentException("The company logo must be a non-interlaced PNG up to 4096×4096 and four megapixels.", nameof(png));
        var supportedDepth = colorType switch { 0 or 3 => bitDepth is 1 or 2 or 4 or 8, 2 or 4 or 6 => bitDepth == 8, _ => false };
        if (!supportedDepth) throw new ArgumentException("The company logo PNG color depth is unsupported.", nameof(png));
        var channelCount = colorType switch { 0 or 3 => 1, 2 => 3, 4 => 2, 6 => 4, _ => 0 };
        var bytesPerPixel = Math.Max(1, (channelCount * bitDepth + 7) / 8);
        if (bytesPerPixel == 0 || (colorType == 3 && (palette is null || palette.Length % 3 != 0)))
            throw new ArgumentException("The company logo PNG color format is unsupported.", nameof(png));
        var rowBytes = checked((width * channelCount * bitDepth + 7) / 8);
        var rawFiltered = new byte[checked(height * (rowBytes + 1))];
        idat.Position = 0;
        using (var zlib = new ZLibStream(idat, CompressionMode.Decompress, leaveOpen: true))
        {
            zlib.ReadExactly(rawFiltered);
            if (zlib.ReadByte() != -1) throw new ArgumentException("The company logo PNG decompressed data is larger than its dimensions allow.", nameof(png));
        }
        var raw = new byte[checked(height * rowBytes)];
        for (var y = 0; y < height; y++)
        {
            var filter = rawFiltered[y * (rowBytes + 1)];
            var sourceOffset = y * (rowBytes + 1) + 1;
            var targetOffset = y * rowBytes;
            for (var x = 0; x < rowBytes; x++)
            {
                var left = x >= bytesPerPixel ? raw[targetOffset + x - bytesPerPixel] : 0;
                var up = y > 0 ? raw[targetOffset + x - rowBytes] : 0;
                var upLeft = y > 0 && x >= bytesPerPixel ? raw[targetOffset + x - rowBytes - bytesPerPixel] : 0;
                var value = rawFiltered[sourceOffset + x];
                raw[targetOffset + x] = filter switch
                {
                    0 => value,
                    1 => unchecked((byte)(value + left)),
                    2 => unchecked((byte)(value + up)),
                    3 => unchecked((byte)(value + ((left + up) >> 1))),
                    4 => unchecked((byte)(value + Paeth(left, up, upLeft))),
                    _ => throw new ArgumentException("The company logo PNG uses an unknown filter.", nameof(png))
                };
            }
        }
        var rgb = new byte[checked(width * height * 3)];
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            var x = pixel % width;
            var y = pixel / width;
            var rowOffset = y * rowBytes;
            var source = rowOffset + x * bytesPerPixel;
            var target = pixel * 3;
            switch (colorType)
            {
                case 0:
                    var graySample = ReadSample(raw, rowOffset, x, bitDepth);
                    SetGray((byte)(graySample * 255 / ((1 << bitDepth) - 1)), 255);
                    break;
                case 2: rgb[target] = raw[source]; rgb[target + 1] = raw[source + 1]; rgb[target + 2] = raw[source + 2]; break;
                case 3:
                    var paletteIndex = ReadSample(raw, rowOffset, x, bitDepth);
                    var paletteOffset = paletteIndex * 3;
                    if (paletteOffset + 2 >= palette!.Length) throw new ArgumentException("The company logo PNG palette index is invalid.", nameof(png));
                    SetRgb(palette[paletteOffset], palette[paletteOffset + 1], palette[paletteOffset + 2], paletteAlpha is not null && paletteIndex < paletteAlpha.Length ? paletteAlpha[paletteIndex] : (byte)255);
                    break;
                case 4: SetGray(raw[source], raw[source + 1]); break;
                case 6: SetRgb(raw[source], raw[source + 1], raw[source + 2], raw[source + 3]); break;
            }
            void SetGray(byte gray, byte alpha) => SetRgb(gray, gray, gray, alpha);
            void SetRgb(byte red, byte green, byte blue, byte alpha)
            {
                rgb[target] = Composite(red, alpha);
                rgb[target + 1] = Composite(green, alpha);
                rgb[target + 2] = Composite(blue, alpha);
            }
        }
        using var compressed = new MemoryStream();
        using (var output = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) output.Write(rgb);
        return new PdfRasterImage(width, height, compressed.ToArray());
    }

    private static byte Composite(byte value, byte alpha) => (byte)((value * alpha + 255 * (255 - alpha) + 127) / 255);
    private static byte ReadSample(byte[] data, int rowOffset, int x, int depth)
    {
        if (depth == 8) return data[rowOffset + x];
        var bitOffset = x * depth;
        var shift = 8 - depth - bitOffset % 8;
        var mask = (1 << depth) - 1;
        return (byte)((data[rowOffset + bitOffset / 8] >> shift) & mask);
    }
    private static int Paeth(int left, int up, int upLeft)
    {
        var p = left + up - upLeft;
        var pa = Math.Abs(p - left);
        var pb = Math.Abs(p - up);
        var pc = Math.Abs(p - upLeft);
        return pa <= pb && pa <= pc ? left : pb <= pc ? up : upLeft;
    }
}
