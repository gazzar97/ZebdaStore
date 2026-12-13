using Microsoft.EntityFrameworkCore;
using Zebda.Domain.Catalog;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Catalog.Queries;

internal sealed record CategoryRow(Guid Id, Guid? ParentId, string Name, string? Slug, Guid? ImageId, int SortOrder, bool IsActive);

/// <summary>
/// The whole (small) category table loaded once per request: tree, visible ids (the category and all ancestors
/// active, docs/05 §3.2), subtrees and tree order. No caching in P2 (NFR-07 is measured in P7.4).
/// </summary>
internal sealed class CategorySnapshot
{
    private CategorySnapshot(IReadOnlyList<CategoryRow> rows)
    {
        ById = rows.ToDictionary(r => r.Id);
        Tree = new CategoryTree(rows.Select(r => (r.Id, r.ParentId)));
        Visible = Tree.VisibleIds(id => ById[id].IsActive);
    }

    public IReadOnlyDictionary<Guid, CategoryRow> ById { get; }

    public CategoryTree Tree { get; }

    public IReadOnlySet<Guid> Visible { get; }

    public static async Task<CategorySnapshot> LoadAsync(ZebdaDbContext dbContext, CancellationToken cancellationToken)
    {
        var rows = await dbContext.Categories.AsNoTracking()
            .Select(c => new CategoryRow(c.Id, c.ParentId, c.Name, c.Slug, c.ImageId, c.SortOrder, c.IsActive))
            .ToListAsync(cancellationToken);
        return new CategorySnapshot(rows);
    }

    /// <summary>Parent before children; siblings by <c>sort_order</c>, then name.</summary>
    public IReadOnlyList<CategoryRow> InTreeOrder() =>
        Tree.InTreeOrder((a, b) =>
        {
            var bySort = ById[a].SortOrder.CompareTo(ById[b].SortOrder);
            return bySort != 0 ? bySort : string.CompareOrdinal(ById[a].Name, ById[b].Name);
        }).Select(id => ById[id]).ToList();

    /// <summary>Visible ids of the subtree of <paramref name="categoryId"/>; empty when unknown or invisible.</summary>
    /// <summary>The category id first, then its ancestors up to the root (promotion targeting, 08 §7).</summary>
    public IReadOnlyList<Guid> PathOf(Guid categoryId)
    {
        var path = new List<Guid>();
        for (Guid? current = categoryId; current is { } id && Tree.Contains(id); current = Tree.ParentOf(id))
        {
            path.Add(id);
        }

        return path;
    }

    public Guid[] VisibleSubtree(Guid categoryId) =>
        Visible.Contains(categoryId) ? Tree.SubtreeOf(categoryId).Where(Visible.Contains).ToArray() : [];
}
