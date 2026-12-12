using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using SkiaSharp;
using Zebda.Application.Catalog.Images;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Infrastructure.Catalog.Images;

/// <summary>Section <c>Catalog:Images</c>.</summary>
public sealed class CatalogImagesOptions
{
    public const string SectionName = "Catalog:Images";

    /// <summary>Uploads decoded at the same time per API instance (memory bound, docs/04 §4.7).</summary>
    [Range(1, 16)]
    public int MaxConcurrentProcessing { get; set; } = 2;
}

/// <summary>
/// SkiaSharp implementation of <see cref="IImageProcessor"/> (D-037): the format comes from the bytes (JPEG/PNG/WebP),
/// dimensions are checked from the header before decoding, large sources are decoded at a reduced scale, the EXIF
/// orientation is applied and WebP q80 renditions (200/600/1200, never upscaled) are encoded without metadata.
/// </summary>
internal sealed class SkiaImageProcessor(IOptions<CatalogImagesOptions> options) : IImageProcessor, IDisposable
{
    public const int WebpQuality = 80;

    private static readonly Dictionary<SKEncodedImageFormat, string> ContentTypes = new()
    {
        [SKEncodedImageFormat.Jpeg] = "image/jpeg",
        [SKEncodedImageFormat.Png] = "image/png",
        [SKEncodedImageFormat.Webp] = "image/webp",
    };

    /// <summary>sRGB: decode target and rendition colour space (the WebP output is tagged-free, browsers assume sRGB).</summary>
    private static readonly SKColorSpace Srgb = SKColorSpace.CreateSrgb();

    private readonly SemaphoreSlim _gate = new(options.Value.MaxConcurrentProcessing, options.Value.MaxConcurrentProcessing);

    public async Task<Result<ProcessedImage>> ProcessAsync(ReadOnlyMemory<byte> source, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return Process(source.Span);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    internal static Result<ProcessedImage> Process(ReadOnlySpan<byte> source)
    {
        if (source.IsEmpty)
        {
            return CatalogErrors.ImageInvalid;
        }

        using var data = SKData.CreateCopy(source);
        using var codec = SKCodec.Create(data);
        if (codec is null || !ContentTypes.TryGetValue(codec.EncodedFormat, out var contentType))
        {
            return CatalogErrors.ImageInvalid;
        }

        // Header only: nothing has been decoded yet.
        var raw = codec.Info;
        if (!CatalogImage.AreValidDimensions(raw.Width, raw.Height))
        {
            return CatalogErrors.ImageDimensionsInvalid;
        }

        var origin = codec.EncodedOrigin;
        var swaps = SwapsAxes(origin);
        var width = swaps ? raw.Height : raw.Width;
        var height = swaps ? raw.Width : raw.Height;

        // Memory bound (docs/04 §4.7): the only full-size buffer is the decode itself. It is reduced once to the Large
        // rendition (still in the stored orientation, so no full-size rotation copy), then oriented; Medium and Thumb
        // are rendered from that ≤ 1200 px bitmap.
        var large = ImageSize.Large.Fit(width, height);
        var decoded = Decode(codec, raw);
        if (decoded is null)
        {
            return CatalogErrors.ImageInvalid;
        }

        // Reduce returns the decoded bitmap itself when it already has the Large size; it disposes nothing.
        SKBitmap reduced;
        try
        {
            reduced = Reduce(decoded, swaps ? large.Height : large.Width, swaps ? large.Width : large.Height);
        }
        catch
        {
            decoded.Dispose();
            throw;
        }

        if (!ReferenceEquals(reduced, decoded))
        {
            decoded.Dispose();
        }

        using var reducedOwner = reduced;
        var oriented = Orient(reduced, origin);
        using var orientedOwner = ReferenceEquals(oriented, reduced) ? null : oriented;

        var renditions = ImageSizes.All
            .Select(size => size == ImageSize.Large ? Encode(oriented, size) : Render(oriented, size, size.Fit(width, height)))
            .ToList();

        return new ProcessedImage(contentType, width, height, renditions);
    }

    /// <summary>
    /// Decodes at the smallest scale the codec supports that still covers the largest rendition (JPEG can decode at
    /// 1/2, 1/4, 1/8), which bounds memory for big photos. Animated images decode their first frame.
    /// </summary>
    private static SKBitmap? Decode(SKCodec codec, SKImageInfo raw)
    {
        var longest = Math.Max(raw.Width, raw.Height);
        var needed = Math.Min(longest, ImageSize.Large.MaxEdge());
        var target = new SKSizeI(raw.Width, raw.Height);
        foreach (var scale in new[] { 0.125f, 0.25f, 0.5f })
        {
            var candidate = codec.GetScaledDimensions(scale);
            if (Math.Max(candidate.Width, candidate.Height) >= needed && candidate.Width * candidate.Height < target.Width * target.Height)
            {
                target = candidate;
                break;
            }
        }

        var alpha = raw.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul;
        var info = new SKImageInfo(target.Width, target.Height, SKImageInfo.PlatformColorType, alpha, Srgb);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());
        if (result is SKCodecResult.Success)
        {
            return bitmap;
        }

        bitmap.Dispose();
        return null;
    }

    private static bool SwapsAxes(SKEncodedOrigin origin) =>
        origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

    /// <summary>
    /// Scales <paramref name="source"/> to <paramref name="width"/> × <paramref name="height"/> (the Large fit, which never upscales the original). Halves first
    /// while the source is more than twice the target (each step a quarter of the previous memory, disposed at once),
    /// then one Mitchell pass; returns <paramref name="source"/> itself when it already has the target size.
    /// </summary>
    internal static SKBitmap Reduce(SKBitmap source, int width, int height)
    {
        if (source.Width == width && source.Height == height)
        {
            return source;
        }

        var current = source;
        while (current.Width >= width * 4 && current.Height >= height * 4)
        {
            var half = Scale(current, current.Width / 2, current.Height / 2, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
            if (!ReferenceEquals(current, source))
            {
                current.Dispose();
            }

            current = half;
        }

        var result = Scale(current, width, height, new SKSamplingOptions(SKCubicResampler.Mitchell));
        if (!ReferenceEquals(current, source))
        {
            current.Dispose();
        }

        return result;
    }

    /// <summary>Draws <paramref name="source"/> into a new bitmap; the source pixels are wrapped, not copied.</summary>
    private static SKBitmap Scale(SKBitmap source, int width, int height, SKSamplingOptions sampling)
    {
        var result = new SKBitmap(new SKImageInfo(width, height, source.ColorType, source.AlphaType, Srgb));
        using var pixels = source.PeekPixels();
        using var image = SKImage.FromPixels(pixels);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawImage(image, new SKRect(0, 0, width, height), sampling);
        canvas.Flush();
        return result;
    }

    /// <summary>
    /// Applies the EXIF orientation so the pixels are upright (the WebP output carries no metadata). Returns
    /// <paramref name="source"/> itself (no copy) when the origin needs no transform; the caller owns both.
    /// </summary>
    internal static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        float w = source.Width;
        float h = source.Height;

        // x' = ScaleX·x + SkewX·y + TransX, y' = SkewY·x + ScaleY·y + TransY.
        SKMatrix? matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => null,
        };

        if (matrix is not { } transform)
        {
            return source;
        }

        var swaps = SwapsAxes(origin);
        var result = new SKBitmap(new SKImageInfo(swaps ? source.Height : source.Width, swaps ? source.Width : source.Height, source.ColorType, source.AlphaType, Srgb));
        using var canvas = new SKCanvas(result);
        canvas.SetMatrix(transform);
        canvas.DrawBitmap(source, 0, 0);
        canvas.Flush();
        return result;
    }

    /// <summary>Renders a smaller rendition from the (≤ 1200 px) Large bitmap.</summary>
    private static ProcessedRendition Render(SKBitmap large, ImageSize size, (int Width, int Height) target)
    {
        var sampling = target.Width * 2 <= large.Width
            ? new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)
            : new SKSamplingOptions(SKCubicResampler.Mitchell);
        using var scaled = Scale(large, target.Width, target.Height, sampling);
        return Encode(scaled, size);
    }

    /// <summary>WebP q80 of <paramref name="bitmap"/> as is (pixels wrapped, not copied).</summary>
    private static ProcessedRendition Encode(SKBitmap bitmap, ImageSize size)
    {
        // Untagged pixmap: the pixels are sRGB already, and no ICC profile (metadata) goes into the WebP.
        using var pixels = new SKPixmap(new SKImageInfo(bitmap.Width, bitmap.Height, bitmap.ColorType, bitmap.AlphaType), bitmap.GetPixels(), bitmap.RowBytes);
        using var webp = pixels.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, WebpQuality))
            ?? throw new InvalidOperationException("WebP encoding failed.");
        return new ProcessedRendition(size, bitmap.Width, bitmap.Height, webp.ToArray());
    }
}
