using SkiaSharp;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>Generated fixture images (no files in the repository).</summary>
public static class TestImages
{
    /// <summary>A minimal 1×1 GIF89a.</summary>
    public static readonly byte[] Gif = Convert.FromBase64String("R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==");

    public static byte[] Jpeg(int width, int height, SKColor? color = null) => Encode(width, height, SKEncodedImageFormat.Jpeg, color ?? SKColors.Goldenrod, opaque: true);

    public static byte[] Png(int width, int height, bool alpha = false, SKColor? color = null) =>
        Encode(width, height, SKEncodedImageFormat.Png, color ?? (alpha ? new SKColor(10, 120, 200, 128) : SKColors.SeaGreen), opaque: !alpha);

    public static byte[] Webp(int width, int height, SKColor? color = null) => Encode(width, height, SKEncodedImageFormat.Webp, color ?? SKColors.SlateBlue, opaque: true);

    /// <summary>A distinct image each call (random colour), so uploads never dedupe by accident.</summary>
    public static byte[] UniqueJpeg(int width = 400, int height = 300) =>
        Jpeg(width, height, new SKColor((byte)Random.Shared.Next(256), (byte)Random.Shared.Next(256), (byte)Random.Shared.Next(256)));

    /// <summary>A JPEG with an EXIF APP1 segment declaring <paramref name="orientation"/> (6 = rotate 90° clockwise).</summary>
    public static byte[] JpegWithOrientation(int width, int height, ushort orientation)
    {
        var jpeg = Jpeg(width, height);
        byte[] tiff =
        [
            (byte)'M', (byte)'M', 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08, // big-endian TIFF header, IFD0 at 8
            0x00, 0x01, // one entry
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, (byte)(orientation >> 8), (byte)orientation, 0x00, 0x00, // Orientation SHORT
            0x00, 0x00, 0x00, 0x00, // no next IFD
        ];
        byte[] exifHeader = [(byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00];
        var length = 2 + exifHeader.Length + tiff.Length;
        byte[] app1 = [0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. exifHeader, .. tiff];
        return [.. jpeg[..2], .. app1, .. jpeg[2..]];
    }

    /// <summary>A small JPEG whose SOF header claims <paramref name="width"/>×<paramref name="height"/> (never decodable at that size).</summary>
    public static byte[] JpegDeclaring(int width, int height)
    {
        var jpeg = Jpeg(120, 120);
        for (var i = 2; i < jpeg.Length - 9; i++)
        {
            if (jpeg[i] == 0xFF && jpeg[i + 1] is 0xC0 or 0xC2)
            {
                jpeg[i + 5] = (byte)(height >> 8);
                jpeg[i + 6] = (byte)height;
                jpeg[i + 7] = (byte)(width >> 8);
                jpeg[i + 8] = (byte)width;
                return jpeg;
            }
        }

        throw new InvalidOperationException("No SOF marker found.");
    }

    /// <summary>Decodes WebP/any bytes and returns (width, height, format, has EXIF origin other than default).</summary>
    public static (int Width, int Height, SKEncodedImageFormat Format, SKEncodedOrigin Origin) Inspect(byte[] bytes)
    {
        using var codec = SKCodec.Create(new MemoryStream(bytes)) ?? throw new InvalidOperationException("Not an image.");
        using var bitmap = SKBitmap.Decode(bytes) ?? throw new InvalidOperationException("Not decodable.");
        return (codec.Info.Width, codec.Info.Height, codec.EncodedFormat, codec.EncodedOrigin);
    }

    private static byte[] Encode(int width, int height, SKEncodedImageFormat format, SKColor color, bool opaque)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, opaque ? SKAlphaType.Opaque : SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        surface.Canvas.Clear(color);

        // A marker in the top-left corner so orientation can be checked after processing.
        using var paint = new SKPaint { Color = SKColors.Red };
        surface.Canvas.DrawRect(0, 0, Math.Max(1, width / 4), Math.Max(1, height / 4), paint);
        using var image = surface.Snapshot();
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }
}
