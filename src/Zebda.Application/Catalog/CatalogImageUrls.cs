using Zebda.Application.Catalog.Browse;
using Zebda.Domain.Catalog;

namespace Zebda.Application.Catalog;

/// <summary>Relative image URLs (<c>/api/v1/images/{id}/{size}</c>, docs/06 §1 Image URLs) and their strong ETags.</summary>
public static class CatalogImageUrls
{
    public const string Prefix = "/api/v1/images/";

    public static string For(Guid imageId, ImageSize size) => $"{Prefix}{imageId:D}/{size.ToKey()}";

    public static string? For(Guid? imageId, ImageSize size) => imageId is { } id ? For(id, size) : null;

    public static ImageUrls Set(Guid imageId) =>
        new(imageId, For(imageId, ImageSize.Thumb), For(imageId, ImageSize.Medium), For(imageId, ImageSize.Large));

    /// <summary><c>"&lt;id without dashes&gt;-&lt;size&gt;"</c>; images are immutable, so the ETag never changes.</summary>
    public static string ETag(Guid imageId, ImageSize size) => $"\"{imageId:N}-{size.ToKey()}\"";
}
