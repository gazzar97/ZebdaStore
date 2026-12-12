using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>
/// Display helpers over the flat admin category list (tree order, docs/06 §3.2). The API enforces the tree rules;
/// these only limit what the UI offers.
/// </summary>
public static class CategoryTreeView
{
    public const int MaxDepth = 3;

    /// <summary>The name prefixed by one dash per level below the root (for selects).</summary>
    public static string Indented(AdminCategoryResponse category)
    {
        ArgumentNullException.ThrowIfNull(category);

        return category.Depth <= 1 ? category.Name : $"{string.Concat(Enumerable.Repeat("— ", category.Depth - 1))}{category.Name}";
    }

    /// <summary>Ids of <paramref name="id"/> and all of its descendants.</summary>
    public static HashSet<Guid> Subtree(IReadOnlyCollection<AdminCategoryResponse> categories, Guid id)
    {
        ArgumentNullException.ThrowIfNull(categories);

        var result = new HashSet<Guid> { id };
        var added = true;
        while (added)
        {
            added = false;
            foreach (var category in categories)
            {
                if (category.ParentId is { } parent && result.Contains(parent) && result.Add(category.Id))
                {
                    added = true;
                }
            }
        }

        return result;
    }

    /// <summary>Levels of the subtree rooted at <paramref name="id"/> (a leaf → 1).</summary>
    public static int SubtreeHeight(IReadOnlyCollection<AdminCategoryResponse> categories, Guid id)
    {
        ArgumentNullException.ThrowIfNull(categories);

        var children = categories.Where(c => c.ParentId == id).ToList();
        return children.Count == 0 ? 1 : 1 + children.Max(c => SubtreeHeight(categories, c.Id));
    }

    /// <summary>
    /// Parents the category may be placed under: not itself or a descendant, and the moved subtree stays within
    /// <see cref="MaxDepth"/> levels. <paramref name="editingId"/> <c>null</c> = a new leaf.
    /// </summary>
    public static IReadOnlyList<AdminCategoryResponse> ValidParents(IReadOnlyCollection<AdminCategoryResponse> categories, Guid? editingId)
    {
        ArgumentNullException.ThrowIfNull(categories);

        var excluded = editingId is { } id ? Subtree(categories, id) : [];
        var height = editingId is { } current ? SubtreeHeight(categories, current) : 1;
        return categories.Where(c => !excluded.Contains(c.Id) && c.Depth + height <= MaxDepth).ToList();
    }

    /// <summary>Products in the subtree of <paramref name="id"/> (the API's <c>productCount</c> is per category).</summary>
    public static int SubtreeProductCount(IReadOnlyCollection<AdminCategoryResponse> categories, Guid id)
    {
        var subtree = Subtree(categories, id);
        return categories.Where(c => subtree.Contains(c.Id)).Sum(c => c.ProductCount);
    }
}
