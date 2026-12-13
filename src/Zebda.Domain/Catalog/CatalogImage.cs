using Zebda.Domain.Common;

namespace Zebda.Domain.Catalog;

/// <summary>
/// Metadata of an uploaded image (<c>catalog.images</c>, auditable as <c>catalog_image</c>). The original is not kept
/// (D-037); the bytes live in <see cref="CatalogImageRendition"/>s.
/// </summary>
public sealed class CatalogImage : Entity, IAuditable
{
    public const int MaxByteLength = 5_242_880;
    public const int MinSide = 100;
    public const int MaxSide = 8000;
    public const long MaxPixels = 50_000_000;

    public static IReadOnlyList<string> ContentTypes { get; } = ["image/jpeg", "image/png", "image/webp"];

    private CatalogImage()
    {
    }

    public string SourceContentType { get; private set; } = string.Empty;

    public int SourceByteLength { get; private set; }

    /// <summary>SHA-256 of the uploaded bytes (dedupe key; not a secret).</summary>
    public byte[] Sha256 { get; private set; } = [];

    public int OriginalWidth { get; private set; }

    public int OriginalHeight { get; private set; }

    public Guid? CreatedByAdminId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <param name="width">Width after applying the EXIF orientation.</param>
    /// <param name="height">Height after applying the EXIF orientation.</param>
    public static CatalogImage Create(
        string sourceContentType,
        int sourceByteLength,
        byte[] sha256,
        int width,
        int height,
        Guid? createdByAdminId,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sha256);
        if (!ContentTypes.Contains(sourceContentType))
        {
            throw new ArgumentException("Unsupported image content type.", nameof(sourceContentType));
        }

        return new CatalogImage
        {
            SourceContentType = sourceContentType,
            SourceByteLength = sourceByteLength,
            Sha256 = sha256,
            OriginalWidth = width,
            OriginalHeight = height,
            CreatedByAdminId = createdByAdminId,
            CreatedAt = now,
        };
    }

    /// <summary>D-037: each side 100–8000 px and at most 50 megapixels.</summary>
    public static bool AreValidDimensions(int width, int height) =>
        width is >= MinSide and <= MaxSide && height is >= MinSide and <= MaxSide && (long)width * height <= MaxPixels;
}

/// <summary>One WebP rendition of a <see cref="CatalogImage"/> (<c>catalog.image_renditions</c>; never auditable).</summary>
public sealed class CatalogImageRendition
{
    private CatalogImageRendition()
    {
    }

    public Guid ImageId { get; private set; }

    public ImageSize Size { get; private set; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public int ByteLength { get; private set; }

    public byte[] Data { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public static CatalogImageRendition Create(Guid imageId, ImageSize size, int width, int height, byte[] webp, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(webp);

        return new CatalogImageRendition
        {
            ImageId = imageId,
            Size = size,
            Width = width,
            Height = height,
            ByteLength = webp.Length,
            Data = webp,
            CreatedAt = now,
        };
    }
}
