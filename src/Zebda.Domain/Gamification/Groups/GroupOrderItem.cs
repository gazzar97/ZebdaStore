namespace Zebda.Domain.Gamification.Groups;

/// <summary>A line of a person: what moves between the group and the personal cart.</summary>
public sealed record GroupItem(Guid VariantId, int Quantity, DateTimeOffset AddedAt);

/// <summary>A line of the organiser's cart, frozen when the group was created (the jsonb of <c>template_items</c>).</summary>
public sealed record TemplateItem(Guid VariantId, int Quantity);

/// <summary>A line in a group (<c>gamification.group_order_items</c>, PK member + variant). Ids and quantities only, like the cart.</summary>
public sealed class GroupOrderItem
{
    private GroupOrderItem()
    {
    }

    internal GroupOrderItem(Guid groupOrderId, Guid memberId, GroupItem item, DateTimeOffset now)
    {
        GroupOrderId = groupOrderId;
        MemberId = memberId;
        VariantId = item.VariantId;
        Quantity = item.Quantity;
        AddedAt = item.AddedAt;
        UpdatedAt = now;
    }

    public Guid GroupOrderId { get; private set; }

    public Guid MemberId { get; private set; }

    public Guid VariantId { get; private set; }

    public int Quantity { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    internal void SetQuantity(int quantity, DateTimeOffset now)
    {
        Quantity = quantity;
        UpdatedAt = now;
    }
}
