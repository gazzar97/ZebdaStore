using System.Text.RegularExpressions;
using Zebda.Domain.Common;

namespace Zebda.Domain.Catalog;

/// <summary>
/// A product category (<c>catalog.categories</c>, auditable). Placement rules need the whole tree and live in
/// <see cref="CategoryTree"/>; categories are deactivated, never deleted.
/// </summary>
public sealed partial class Category : Entity, IAuditable
{
    public const int MinNameLength = 2;
    public const int MaxNameLength = 50;
    public const int MinSlugLength = 2;
    public const int MaxSlugLength = 60;

    private Category()
    {
    }

    public Guid? ParentId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Slug { get; private set; }

    public Guid? ImageId { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>A new, active category at <paramref name="sortOrder"/> among its siblings.</summary>
    public static Category Create(string name, string? slug, Guid? parentId, Guid? imageId, int sortOrder, DateTimeOffset now) =>
        new()
        {
            Name = NormalizeName(name),
            Slug = NormalizeSlug(slug),
            ParentId = parentId,
            ImageId = imageId,
            SortOrder = sortOrder,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public void Update(string name, string? slug, Guid? imageId, DateTimeOffset now)
    {
        Name = NormalizeName(name);
        Slug = NormalizeSlug(slug);
        ImageId = imageId;
        UpdatedAt = now;
    }

    /// <summary>Moves under <paramref name="parentId"/> at <paramref name="sortOrder"/> (callers check <see cref="CategoryTree.CanPlace"/>).</summary>
    public void MoveTo(Guid? parentId, int sortOrder, DateTimeOffset now)
    {
        ParentId = parentId;
        SortOrder = sortOrder;
        UpdatedAt = now;
    }

    public void SetSortOrder(int sortOrder, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sortOrder);
        if (SortOrder != sortOrder)
        {
            SortOrder = sortOrder;
            UpdatedAt = now;
        }
    }

    /// <returns><c>true</c> when the state changed.</returns>
    public bool Activate(DateTimeOffset now) => SetActive(true, now);

    /// <returns><c>true</c> when the state changed.</returns>
    public bool Deactivate(DateTimeOffset now) => SetActive(false, now);

    /// <summary>Trimmed, inner whitespace collapsed.</summary>
    public static string NormalizeName(string? name) => CollapseWhitespace(name);

    /// <summary>Key for the case-insensitive sibling-name rule.</summary>
    public static string NameKey(string? name) => NormalizeName(name).ToLowerInvariant();

    /// <summary><c>null</c>/blank → <c>null</c>, else trimmed.</summary>
    public static string? NormalizeSlug(string? slug) => string.IsNullOrWhiteSpace(slug) ? null : slug.Trim();

    /// <summary><c>^[a-z0-9]+(-[a-z0-9]+)*$</c>, 2–60 characters.</summary>
    public static bool IsValidSlug(string? slug) =>
        slug is { Length: >= MinSlugLength and <= MaxSlugLength } && SlugPattern().IsMatch(slug);

    internal static string CollapseWhitespace(string? value) =>
        string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private bool SetActive(bool active, DateTimeOffset now)
    {
        if (IsActive == active)
        {
            return false;
        }

        IsActive = active;
        UpdatedAt = now;
        return true;
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
