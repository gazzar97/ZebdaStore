namespace Zebda.Domain.Catalog;

/// <summary>
/// The category hierarchy as <c>(id, parentId)</c> pairs: depth, subtree height, descendants and placement rules
/// (≤ 3 levels including the moved subtree, no cycles — docs/05 §3.2).
/// </summary>
public sealed class CategoryTree
{
    public const int MaxDepth = 3;

    private readonly Dictionary<Guid, Guid?> _parents;
    private readonly Dictionary<Guid, List<Guid>> _children = [];
    private readonly List<Guid> _roots = [];

    public CategoryTree(IEnumerable<(Guid Id, Guid? ParentId)> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        _parents = nodes.ToDictionary(n => n.Id, n => n.ParentId);
        foreach (var (id, parentId) in _parents)
        {
            if (parentId is { } parent && _parents.ContainsKey(parent))
            {
                if (!_children.TryGetValue(parent, out var list))
                {
                    _children[parent] = list = [];
                }

                list.Add(id);
            }
            else
            {
                _roots.Add(id);
            }
        }
    }

    public IReadOnlyCollection<Guid> Ids => _parents.Keys;

    public bool Contains(Guid id) => _parents.ContainsKey(id);

    public Guid? ParentOf(Guid id) => _parents.TryGetValue(id, out var parent) ? parent : null;

    /// <summary>Direct children of <paramref name="parentId"/> (<c>null</c> = roots), unordered.</summary>
    public IReadOnlyList<Guid> ChildrenOf(Guid? parentId) =>
        parentId is { } id ? (_children.TryGetValue(id, out var list) ? list : []) : _roots;

    /// <summary>A root is depth 1. Unknown ids → 0.</summary>
    public int Depth(Guid id)
    {
        var depth = 0;
        Guid? current = id;
        while (current is { } node && _parents.TryGetValue(node, out var parent) && depth <= _parents.Count)
        {
            depth++;
            current = parent;
        }

        return depth;
    }

    /// <summary>Levels in the subtree rooted at <paramref name="id"/> (a leaf is 1). Unknown ids → 0.</summary>
    public int SubtreeHeight(Guid id)
    {
        if (!Contains(id))
        {
            return 0;
        }

        var height = 0;
        var level = new List<Guid> { id };
        var seen = new HashSet<Guid>();
        while (level.Count > 0)
        {
            height++;
            level = level.Where(seen.Add).SelectMany(n => ChildrenOf(n)).ToList();
        }

        return height;
    }

    /// <summary>The category and all its descendants.</summary>
    public IReadOnlyList<Guid> SubtreeOf(Guid id)
    {
        if (!Contains(id))
        {
            return [];
        }

        var result = new List<Guid>();
        var seen = new HashSet<Guid>();
        var stack = new Stack<Guid>([id]);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (!seen.Add(node))
            {
                continue;
            }

            result.Add(node);
            foreach (var child in ChildrenOf(node))
            {
                stack.Push(child);
            }
        }

        return result;
    }

    /// <summary>Whether <paramref name="candidate"/> is a strict descendant of <paramref name="of"/>.</summary>
    public bool IsDescendant(Guid candidate, Guid of)
    {
        var steps = 0;
        var current = ParentOf(candidate);
        while (current is { } node && steps++ <= _parents.Count)
        {
            if (node == of)
            {
                return true;
            }

            current = ParentOf(node);
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="categoryId"/> (<c>null</c> = a new category) may sit under <paramref name="newParentId"/>
    /// (<c>null</c> = root): the parent exists, is neither the category nor one of its descendants, and the deepest
    /// node of the moved subtree stays within <see cref="MaxDepth"/>.
    /// </summary>
    public bool CanPlace(Guid? categoryId, Guid? newParentId)
    {
        var height = categoryId is { } id ? Math.Max(1, SubtreeHeight(id)) : 1;
        if (newParentId is not { } parent)
        {
            return height <= MaxDepth;
        }

        if (!Contains(parent))
        {
            return false;
        }

        if (categoryId is { } self && (self == parent || IsDescendant(parent, self)))
        {
            return false;
        }

        return Depth(parent) + height <= MaxDepth;
    }

    /// <summary>Categories that are active and whose ancestors are all active (docs/05 §3.2 visibility).</summary>
    public IReadOnlySet<Guid> VisibleIds(Func<Guid, bool> isActive)
    {
        ArgumentNullException.ThrowIfNull(isActive);

        var visible = new HashSet<Guid>();
        var stack = new Stack<Guid>(_roots.Where(isActive));
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (!visible.Add(node))
            {
                continue;
            }

            foreach (var child in ChildrenOf(node).Where(isActive))
            {
                stack.Push(child);
            }
        }

        return visible;
    }

    /// <summary>Depth-first tree order: a parent precedes its children; siblings ordered by <paramref name="siblingOrder"/>.</summary>
    public IReadOnlyList<Guid> InTreeOrder(Comparison<Guid> siblingOrder)
    {
        ArgumentNullException.ThrowIfNull(siblingOrder);

        var result = new List<Guid>(_parents.Count);
        var seen = new HashSet<Guid>();
        Visit(_roots);
        return result;

        void Visit(IReadOnlyList<Guid> siblings)
        {
            var ordered = siblings.ToList();
            ordered.Sort(siblingOrder);
            foreach (var node in ordered.Where(seen.Add))
            {
                result.Add(node);
                Visit(ChildrenOf(node));
            }
        }
    }
}
