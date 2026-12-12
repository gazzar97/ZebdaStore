using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Application.Catalog.Images;

/// <summary>One WebP rendition produced by <see cref="IImageProcessor"/>.</summary>
public sealed record ProcessedRendition(ImageSize Size, int Width, int Height, byte[] Webp);

/// <summary>A validated, oriented image and its renditions; <see cref="Width"/>/<see cref="Height"/> are after the EXIF orientation.</summary>
public sealed record ProcessedImage(string SourceContentType, int Width, int Height, IReadOnlyList<ProcessedRendition> Renditions);

/// <summary>
/// Decode + validate + orient + resize + encode (docs/04 §4.7, D-037). Pure CPU; implemented with SkiaSharp in
/// Infrastructure. Failures: <c>image.invalid</c>, <c>image.dimensions_invalid</c>.
/// </summary>
public interface IImageProcessor
{
    Task<Result<ProcessedImage>> ProcessAsync(ReadOnlyMemory<byte> source, CancellationToken cancellationToken);
}

/// <summary>Metadata of a stored image.</summary>
public sealed record StoredImage(Guid Id, int Width, int Height);

/// <summary>The bytes of one rendition.</summary>
public sealed record ImageRenditionData(byte[] Data);

/// <summary>Image storage (D-011): PostgreSQL now, object storage later without a contract change.</summary>
public interface IImageStore
{
    Task<StoredImage?> FindBySha256Async(byte[] sha256, CancellationToken cancellationToken);

    /// <summary>Adds the image and its renditions to the unit of work.</summary>
    void Add(CatalogImage image, IReadOnlyList<CatalogImageRendition> renditions);

    /// <summary>
    /// Removes an added-but-unsaved image, its renditions and the audit entries written for it from the unit of work
    /// (after losing a sha256 race), so the scoped context holds no pending inserts.
    /// </summary>
    void Discard(CatalogImage image, IReadOnlyList<CatalogImageRendition> renditions);

    /// <summary>Rendition bytes only, no tracking; <c>null</c> when unknown.</summary>
    Task<ImageRenditionData?> GetRenditionAsync(Guid imageId, ImageSize size, CancellationToken cancellationToken);

    /// <summary>The ids among <paramref name="ids"/> that exist.</summary>
    Task<IReadOnlySet<Guid>> GetExistingIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
