namespace Zebda.Domain.Catalog;

/// <summary>A stored WebP rendition size (docs/05 §3.2 <c>image_renditions.size</c>).</summary>
public enum ImageSize
{
    /// <summary>Fits 200 × 200; stored as <c>thumb</c>.</summary>
    Thumb,

    /// <summary>Fits 600 × 600; stored as <c>medium</c>.</summary>
    Medium,

    /// <summary>Fits 1200 × 1200; stored as <c>large</c>.</summary>
    Large,
}

public static class ImageSizes
{
    public static IReadOnlyList<ImageSize> All { get; } = [ImageSize.Thumb, ImageSize.Medium, ImageSize.Large];

    /// <summary>Longest edge of the square the rendition fits in.</summary>
    public static int MaxEdge(this ImageSize size) => size switch
    {
        ImageSize.Thumb => 200,
        ImageSize.Medium => 600,
        ImageSize.Large => 1200,
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown image size."),
    };

    /// <summary>The stored/URL value: <c>thumb</c>, <c>medium</c>, <c>large</c>.</summary>
    public static string ToKey(this ImageSize size) => size switch
    {
        ImageSize.Thumb => "thumb",
        ImageSize.Medium => "medium",
        ImageSize.Large => "large",
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown image size."),
    };

    public static bool TryParse(string? key, out ImageSize size)
    {
        foreach (var candidate in All)
        {
            if (string.Equals(candidate.ToKey(), key, StringComparison.Ordinal))
            {
                size = candidate;
                return true;
            }
        }

        size = default;
        return false;
    }

    /// <summary>Target size that fits <paramref name="size"/> without upscaling, keeping the aspect ratio.</summary>
    public static (int Width, int Height) Fit(this ImageSize size, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var scale = Math.Min(1d, size.MaxEdge() / (double)Math.Max(width, height));
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }
}
