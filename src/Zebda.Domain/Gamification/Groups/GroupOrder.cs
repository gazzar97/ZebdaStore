using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Domain.Gamification.Groups;

/// <summary>
/// A group order (<c>gamification.group_orders</c>, 08 §2) with its people and their items. Every change happens under the lock of
/// its row. It is not auditable: customers change it, and <see cref="GamificationEvent"/> is the trail.
/// </summary>
public sealed class GroupOrder : Entity
{
    public const int MaxLinesPerMember = 50;
    public const int MinQuantity = 1;
    public const int MaxQuantity = 999;

    private readonly List<GroupOrderMember> _members = [];
    private readonly List<GroupOrderItem> _items = [];

    private GroupOrder()
    {
    }

    public Guid CampaignId { get; private set; }

    /// <summary>The campaign's rules when the group was created; later changes of the campaign do not reach the group.</summary>
    public CampaignRules RulesSnapshot { get; private set; } = null!;

    public Guid OrganiserId { get; private set; }

    public string InviteCode { get; private set; } = string.Empty;

    /// <summary>The stored status; it can lag behind <see cref="StatusAt"/>.</summary>
    public GroupOrderStatus Status { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Only for <see cref="ParticipationRule.CopyOrganiserCart"/>.</summary>
    public IReadOnlyList<TemplateItem>? TemplateItems { get; private set; }

    public Guid? OrderId { get; private set; }

    public int? QualifyingMembersAtCheckout { get; private set; }

    public bool FlaggedSuspicious { get; private set; }

    public string? FlagReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>The last change by a member (not the organiser) of own items.</summary>
    public DateTimeOffset? ItemsChangedAt { get; private set; }

    public DateTimeOffset? ItemsNotifiedAt { get; private set; }

    public DateTimeOffset? ExpiringNotifiedAt { get; private set; }

    public string? CloseReason { get; private set; }

    /// <summary>Everybody who ever joined, by <see cref="GroupOrderMember.JoinedAt"/>.</summary>
    public IReadOnlyList<GroupOrderMember> Members => _members.OrderBy(m => m.JoinedAt).ThenBy(m => m.Id).ToList();

    /// <summary>The lines of everybody, in the order they were added.</summary>
    public IReadOnlyList<GroupOrderItem> Items => _items.OrderBy(i => i.AddedAt).ThenBy(i => i.VariantId).ThenBy(i => i.MemberId).ToList();

    /// <summary>Without the organiser, as in <see cref="GroupRules.MaxMembers"/>.</summary>
    public int ActiveMemberCount => _members.Count(m => m is { Role: GroupMemberRole.Member, Status: GroupMemberStatus.Active });

    /// <param name="items">The organiser's cart; also lines with an issue and more than <see cref="MaxLinesPerMember"/>, so nothing is lost.</param>
    public static GroupOrder Create(
        Campaign campaign, Guid organiserId, JoinFacts organiser, string inviteCode, IReadOnlyList<GroupItem> items, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(organiser);
        ArgumentNullException.ThrowIfNull(items);

        var windowEnd = now.AddMinutes(campaign.Rules.Group.JoinWindowMinutes);
        var group = new GroupOrder
        {
            CampaignId = campaign.Id,
            RulesSnapshot = campaign.Rules,
            OrganiserId = organiserId,
            InviteCode = inviteCode,
            Status = GroupOrderStatus.Open,
            ExpiresAt = windowEnd < campaign.EndsAt ? windowEnd : campaign.EndsAt,
            TemplateItems = campaign.Rules.Participation.Rule == ParticipationRule.CopyOrganiserCart
                ? [.. items.Select(i => new TemplateItem(i.VariantId, i.Quantity))]
                : null,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var member = new GroupOrderMember(group.Id, organiserId, GroupMemberRole.Organiser);
        member.Join(organiser, now);
        group._members.Add(member);
        group._items.AddRange(items.Select(i => new GroupOrderItem(group.Id, member.Id, i, now)));
        return group;
    }

    /// <summary><see cref="GroupOrderStatus.Expired"/> when open and <c>expiresAt ≤ now</c>, also before the job has run.</summary>
    public GroupOrderStatus StatusAt(DateTimeOffset now) => StatusAt(Status, ExpiresAt, now);

    /// <summary>The same for a group that was read without the aggregate.</summary>
    public static GroupOrderStatus StatusAt(GroupOrderStatus stored, DateTimeOffset expiresAt, DateTimeOffset now) =>
        stored == GroupOrderStatus.Open && expiresAt <= now ? GroupOrderStatus.Expired : stored;

    /// <summary><c>group.closed</c> or <c>group.expired</c>.</summary>
    public Result CheckOpen(DateTimeOffset now) => StatusAt(now) switch
    {
        GroupOrderStatus.Open => Result.Success(),
        GroupOrderStatus.Expired => GroupErrors.Expired,
        _ => GroupErrors.Closed,
    };

    public GroupOrderMember? ActiveMember(Guid customerId) =>
        _members.FirstOrDefault(m => m.CustomerId == customerId && m.Status == GroupMemberStatus.Active);

    /// <summary>In any status, also after leaving.</summary>
    public GroupOrderMember? FindMember(Guid memberId) => _members.FirstOrDefault(m => m.Id == memberId);

    public GroupOrderItem? FindItem(Guid memberId, Guid variantId) => _items.FirstOrDefault(i => i.MemberId == memberId && i.VariantId == variantId);

    /// <summary>Every check of <see cref="Join"/> except the free place. The caller checks other groups between the two.</summary>
    public Result CheckJoin(Guid customerId, DateTimeOffset now)
    {
        if (customerId == OrganiserId)
        {
            return GroupErrors.OrganiserCannotJoin.WithExtension(GroupErrors.GroupOrderIdExtension, Id);
        }

        return _members.FirstOrDefault(m => m.CustomerId == customerId)?.Status switch
        {
            GroupMemberStatus.Active => GroupErrors.AlreadyMember.WithExtension(GroupErrors.GroupOrderIdExtension, Id),
            GroupMemberStatus.Removed => GroupErrors.MemberRemoved,
            _ => CheckOpen(now),
        };
    }

    /// <summary>
    /// The only place that lets a person in, so the only place that keeps <see cref="GroupRules.MaxMembers"/>. A person who left
    /// takes a place again, on the same row and without the old items (D-072).
    /// </summary>
    public Result Join(Guid customerId, JoinFacts facts, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(facts);

        var allowed = CheckJoin(customerId, now);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        if (ActiveMemberCount >= RulesSnapshot.Group.MaxMembers)
        {
            return GroupErrors.Full;
        }

        var member = _members.FirstOrDefault(m => m.CustomerId == customerId);
        if (member is null)
        {
            member = new GroupOrderMember(Id, customerId, GroupMemberRole.Member);
            _members.Add(member);
        }

        member.Join(facts, now);
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// The person's own line: <c>errors.quantity</c>, or <c>cart.line_limit_reached</c> for a new line when there are already
    /// <see cref="MaxLinesPerMember"/>. The caller checks stock and the spend limit. The same quantity changes nothing.
    /// </summary>
    public Result SetItem(Guid memberId, Guid variantId, int quantity, DateTimeOffset now)
    {
        var member = ActiveInOpenGroup(memberId, now);
        if (quantity is < MinQuantity or > MaxQuantity)
        {
            return GroupErrors.QuantityOutOfRange;
        }

        var item = FindItem(memberId, variantId);
        if (item?.Quantity == quantity)
        {
            return Result.Success();
        }

        if (item is not null)
        {
            item.SetQuantity(quantity, now);
        }
        else if (_items.Count(i => i.MemberId == memberId) >= MaxLinesPerMember)
        {
            return GroupErrors.LineLimitReached;
        }
        else
        {
            _items.Add(new GroupOrderItem(Id, memberId, new GroupItem(variantId, quantity, now), now));
        }

        ItemsChanged(member, now);
        return Result.Success();
    }

    /// <param name="byOrganiser">The organiser takes away an item of someone else, which is no news for the organiser.</param>
    /// <returns><c>true</c> when the line existed.</returns>
    public bool RemoveItem(Guid memberId, Guid variantId, DateTimeOffset now, bool byOrganiser = false)
    {
        if (FindItem(memberId, variantId) is not { } item)
        {
            return false;
        }

        var member = ActiveInOpenGroup(memberId, now);
        _items.Remove(item);
        if (byOrganiser)
        {
            UpdatedAt = now;
        }
        else
        {
            ItemsChanged(member, now);
        }

        return true;
    }

    /// <summary>The member goes and the items with them.</summary>
    public void Leave(Guid memberId, DateTimeOffset now) => End(memberId, GroupMemberStatus.Left, now);

    /// <summary>As <see cref="Leave"/>, but the member cannot come back (D-072).</summary>
    public void Remove(Guid memberId, DateTimeOffset now) => End(memberId, GroupMemberStatus.Removed, now);

    /// <summary><see cref="GroupOrderStatus.Expired"/> or <see cref="GroupOrderStatus.Cancelled"/>. Deletes all items and returns the organiser's.</summary>
    public IReadOnlyList<GroupItem> Close(GroupOrderStatus status, DateTimeOffset now)
    {
        if (status is not (GroupOrderStatus.Expired or GroupOrderStatus.Cancelled))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "A group is closed as expired or cancelled.");
        }

        if (Status != GroupOrderStatus.Open)
        {
            throw new InvalidOperationException($"Group order {Id} is already {Status}.");
        }

        var organiser = _members.First(m => m.Role == GroupMemberRole.Organiser);
        var returned = Items.Where(i => i.MemberId == organiser.Id).Select(i => new GroupItem(i.VariantId, i.Quantity, i.AddedAt)).ToList();
        _items.Clear();
        Status = status;
        ClosedAt = now;
        UpdatedAt = now;
        return returned;
    }

    private void End(Guid memberId, GroupMemberStatus status, DateTimeOffset now)
    {
        var member = ActiveInOpenGroup(memberId, now);
        if (member.Role == GroupMemberRole.Organiser)
        {
            throw new InvalidOperationException("The organiser stays in the group until it is closed.");
        }

        _items.RemoveAll(i => i.MemberId == memberId);
        member.End(status, now);
        UpdatedAt = now;
    }

    private void ItemsChanged(GroupOrderMember member, DateTimeOffset now)
    {
        UpdatedAt = now;
        if (member.Role == GroupMemberRole.Member)
        {
            ItemsChangedAt = now;
        }
    }

    /// <summary>The caller has already answered the customer when one of these fails, so here it is a mistake in the code.</summary>
    private GroupOrderMember ActiveInOpenGroup(Guid memberId, DateTimeOffset now) =>
        StatusAt(now) == GroupOrderStatus.Open && FindMember(memberId) is { Status: GroupMemberStatus.Active } member
            ? member
            : throw new InvalidOperationException($"Member {memberId} is not active in an open group order {Id}.");
}
