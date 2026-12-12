using Zebda.Domain.Common;

namespace Zebda.Domain.Catalog;

/// <summary>
/// A product (<c>catalog.products</c>, auditable). New products are inactive; activation needs an active variant.
/// Variants are separate aggregates (<see cref="ProductVariant"/>) with their own concurrency token.
/// </summary>
public sealed class Product : Entity, IAuditable
{
    public const int MinNameLength = 2;
    public const int MaxNameLength = 150;
    public const int MaxDescriptionLength = 2000;
    public const int MaxImages = 10;

    private readonly List<ProductImage> _images = [];

    private Product()
    {
    }

    public string Name { get; private set; } = string.Empty;

    /// <summary><see cref="ArabicText.Normalize"/> of <see cref="Name"/> (search column).</summary>
    public string NameNormalized { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public Guid CategoryId { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Images in display order (the first is the main image).</summary>
    public IReadOnlyList<ProductImage> Images => _images.OrderBy(i => i.SortOrder).ToList();

    public static Product Create(string name, string? description, Guid categoryId, DateTimeOffset now)
    {
        var product = new Product { IsActive = false, CreatedAt = now };
        product.Apply(name, description, categoryId, now);
        return product;
    }

    public void Update(string name, string? description, Guid categoryId, DateTimeOffset now) =>
        Apply(name, description, categoryId, now);

    /// <summary>Activation needs ≥ 1 active variant (<c>catalog.product_not_activatable</c>); idempotent.</summary>
    public Result Activate(bool hasActiveVariant, DateTimeOffset now)
    {
        if (!hasActiveVariant)
        {
            return CatalogErrors.ProductNotActivatable;
        }

        if (!IsActive)
        {
            IsActive = true;
            UpdatedAt = now;
        }

        return Result.Success();
    }

    /// <returns><c>true</c> when the state changed.</returns>
    public bool Deactivate(DateTimeOffset now)
    {
        if (!IsActive)
        {
            return false;
        }

        IsActive = false;
        UpdatedAt = now;
        return true;
    }

    /// <summary>
    /// Replaces the ordered image list (0–10 distinct ids; <c>errors.imageIds</c> otherwise): kept images get their new
    /// position, missing ones are removed and new ones added, so only real changes are saved (and audited).
    /// </summary>
    public Result SetImages(IReadOnlyList<Guid> imageIds)
    {
        ArgumentNullException.ThrowIfNull(imageIds);

        if (imageIds.Count > MaxImages)
        {
            return CatalogErrors.Field("imageIds", $"يمكن إضافة {MaxImages} صور على الأكثر");
        }

        if (imageIds.Distinct().Count() != imageIds.Count)
        {
            return CatalogErrors.Field("imageIds", "الصورة مكررة");
        }

        _images.RemoveAll(i => !imageIds.Contains(i.ImageId));
        for (var index = 0; index < imageIds.Count; index++)
        {
            var existing = _images.FirstOrDefault(i => i.ImageId == imageIds[index]);
            if (existing is null)
            {
                _images.Add(new ProductImage(Id, imageIds[index], index));
            }
            else
            {
                existing.SortOrder = index;
            }
        }

        return Result.Success();
    }

    /// <summary>Trimmed, inner whitespace collapsed.</summary>
    public static string NormalizeName(string? name) => Category.CollapseWhitespace(name);

    /// <summary>Empty/blank → <c>null</c>, else trimmed.</summary>
    public static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private void Apply(string name, string? description, Guid categoryId, DateTimeOffset now)
    {
        Name = NormalizeName(name);
        NameNormalized = ArabicText.Normalize(Name);
        Description = NormalizeDescription(description);
        CategoryId = categoryId;
        UpdatedAt = now;
    }
}

/// <summary>An image of a product at a display position (<c>catalog.product_images</c>, auditable).</summary>
public sealed class ProductImage : IAuditable
{
    private ProductImage()
    {
    }

    internal ProductImage(Guid productId, Guid imageId, int sortOrder)
    {
        ProductId = productId;
        ImageId = imageId;
        SortOrder = sortOrder;
    }

    public Guid ProductId { get; private set; }

    public Guid ImageId { get; private set; }

    public int SortOrder { get; internal set; }
}
