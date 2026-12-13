using Zebda.Domain.Catalog;

namespace Zebda.Domain.Tests.Catalog;

public class CategoryTreeTests
{
    // root ─ child ─ grandchild ; root ─ child2 ; other (root) ; leafRoot (root)
    private static readonly Guid Root = Guid.CreateVersion7();
    private static readonly Guid Child = Guid.CreateVersion7();
    private static readonly Guid Grandchild = Guid.CreateVersion7();
    private static readonly Guid Child2 = Guid.CreateVersion7();
    private static readonly Guid Other = Guid.CreateVersion7();
    private static readonly Guid OtherChild = Guid.CreateVersion7();

    private static CategoryTree Tree() => new([
        (Root, null), (Child, Root), (Grandchild, Child), (Child2, Root), (Other, null), (OtherChild, Other),
    ]);

    [Fact]
    public void Depth_RootIsOne_UnknownIsZero()
    {
        var tree = Tree();

        tree.Depth(Root).ShouldBe(1);
        tree.Depth(Child).ShouldBe(2);
        tree.Depth(Grandchild).ShouldBe(3);
        tree.Depth(Guid.NewGuid()).ShouldBe(0);
    }

    [Fact]
    public void SubtreeHeight_CountsLevels()
    {
        var tree = Tree();

        tree.SubtreeHeight(Root).ShouldBe(3);
        tree.SubtreeHeight(Child).ShouldBe(2);
        tree.SubtreeHeight(Grandchild).ShouldBe(1);
        tree.SubtreeHeight(Guid.NewGuid()).ShouldBe(0);
    }

    [Fact]
    public void Navigation_ParentsChildrenAndSubtrees()
    {
        var tree = Tree();

        tree.Contains(Root).ShouldBeTrue();
        tree.Ids.Count.ShouldBe(6);
        tree.ParentOf(Child).ShouldBe(Root);
        tree.ParentOf(Root).ShouldBeNull();
        tree.ChildrenOf(null).ShouldBe([Root, Other], ignoreOrder: true);
        tree.ChildrenOf(Root).ShouldBe([Child, Child2], ignoreOrder: true);
        tree.ChildrenOf(Grandchild).ShouldBeEmpty();
        tree.SubtreeOf(Root).ShouldBe([Root, Child, Grandchild, Child2], ignoreOrder: true);
        tree.SubtreeOf(Guid.NewGuid()).ShouldBeEmpty();
        tree.IsDescendant(Grandchild, Root).ShouldBeTrue();
        tree.IsDescendant(Root, Grandchild).ShouldBeFalse();
        tree.IsDescendant(Root, Root).ShouldBeFalse();
    }

    [Fact]
    public void CanPlace_NewCategories_UpToThreeLevels()
    {
        var tree = Tree();

        tree.CanPlace(null, null).ShouldBeTrue();
        tree.CanPlace(null, Root).ShouldBeTrue();
        tree.CanPlace(null, Child).ShouldBeTrue();
        tree.CanPlace(null, Grandchild).ShouldBeFalse();
        tree.CanPlace(null, Guid.NewGuid()).ShouldBeFalse();
    }

    [Fact]
    public void CanPlace_Moves_RejectCyclesAndDepthOverflow()
    {
        var tree = Tree();

        tree.CanPlace(Root, Grandchild).ShouldBeFalse();
        tree.CanPlace(Root, Root).ShouldBeFalse();
        tree.CanPlace(Child, Child2).ShouldBeFalse();
        tree.CanPlace(Child, Other).ShouldBeTrue();
        tree.CanPlace(Child, OtherChild).ShouldBeFalse();
        tree.CanPlace(Grandchild, OtherChild).ShouldBeTrue();
        tree.CanPlace(Child, null).ShouldBeTrue();
        tree.CanPlace(OtherChild, Child2).ShouldBeTrue();
        tree.CanPlace(Other, Child2).ShouldBeFalse();
        tree.CanPlace(Other, Grandchild).ShouldBeFalse();
    }

    [Fact]
    public void VisibleIds_NeedEveryAncestorActive()
    {
        var tree = Tree();
        var inactive = new HashSet<Guid> { Child, OtherChild };

        var visible = tree.VisibleIds(id => !inactive.Contains(id));

        visible.ShouldBe([Root, Child2, Other], ignoreOrder: true);
    }

    [Fact]
    public void InTreeOrder_ParentsBeforeChildren_SiblingsByComparison()
    {
        var order = new Dictionary<Guid, int> { [Root] = 1, [Other] = 0, [Child] = 1, [Child2] = 0, [Grandchild] = 0, [OtherChild] = 0 };

        var result = Tree().InTreeOrder((a, b) => order[a].CompareTo(order[b]));

        result.ShouldBe([Other, OtherChild, Root, Child2, Child, Grandchild]);
    }

    [Fact]
    public void BrokenData_WithACycle_DoesNotLoop()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var tree = new CategoryTree([(a, b), (b, a)]);

        tree.IsDescendant(a, Guid.NewGuid()).ShouldBeFalse();
        tree.SubtreeOf(a).Count.ShouldBe(2);
        tree.SubtreeHeight(a).ShouldBeGreaterThan(0);
        tree.InTreeOrder((x, y) => x.CompareTo(y)).ShouldBeEmpty();
    }
}
