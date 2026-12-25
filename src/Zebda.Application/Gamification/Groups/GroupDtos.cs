using Zebda.Application.Common.Paging;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary><c>POST /group-orders</c>; a missing id answers <c>errors.campaignId</c>.</summary>
public sealed record CreateGroupOrderRequest(Guid? CampaignId);

/// <summary>1–999, the caller's own line.</summary>
public sealed record SetGroupItemRequest(int Quantity);

public enum GroupQualification
{
    Qualifies,
    NotYet,
    NotEligible,
}

/// <summary>
/// A group as one person of it may see it (06 §2.6, 08 §8). What is <c>null</c> depends on the viewer and on the status:
/// <see cref="GroupViewBuilder"/> is the only place that decides it.
/// </summary>
/// <param name="InviteUrl"><c>null</c> while no public address is configured; the code always works.</param>
/// <param name="SecondsRemaining">Rounded up; 0 when the group is not open.</param>
/// <param name="CanManage">The viewer is the organiser and the group is open; <paramref name="ViewerRole"/> says who the organiser is.</param>
/// <param name="MemberCount">Without the organiser, like <paramref name="MaxMembers"/>.</param>
/// <param name="Members">The organiser first, then in the order of joining.</param>
/// <param name="Reward">Organiser of an open group only.</param>
/// <param name="Totals">Organiser of an open group only.</param>
/// <param name="OrganiserLimitReached">Organiser of an open group only.</param>
/// <param name="NoRewardText">Members of an open group only. Shown in place of the reward texts of the campaign.</param>
/// <param name="OrderId">Organiser only, after checkout.</param>
/// <param name="OrderStatus">After checkout.</param>
public sealed record GroupOrderResponse(
    Guid Id,
    GroupOrderStatus Status,
    string InviteCode,
    string? InviteUrl,
    DateTime ExpiresAt,
    int SecondsRemaining,
    GroupCampaign Campaign,
    GroupOrganiser Organiser,
    GroupMemberRole ViewerRole,
    Guid ViewerMemberId,
    bool CanManage,
    int MemberCount,
    int MaxMembers,
    IReadOnlyList<GroupMember> Members,
    GroupReward? Reward,
    GroupTotals? Totals,
    bool? OrganiserLimitReached,
    string? NoRewardText,
    Guid? OrderId,
    OrderStatusKind? OrderStatus);

/// <summary>The title as it is now; the texts from the rules the group was created with.</summary>
public sealed record GroupCampaign(Guid Id, string Title, string ParticipationRuleText, string RewardText, string? InviteeRewardText);

public sealed record GroupOrganiser(string FirstName);

/// <summary>In the rows of other people a member gets only the id, the name, the role and the number of lines.</summary>
/// <param name="ItemCount">Lines; 0 after <c>Expired</c> and <c>Cancelled</c>.</param>
/// <param name="Subtotal">Lines without an issue.</param>
/// <param name="Qualification"><c>null</c> for the organiser.</param>
public sealed record GroupMember(
    Guid MemberId,
    string FirstName,
    GroupMemberRole Role,
    int ItemCount,
    JoinChannel? JoinedVia,
    long? Subtotal,
    GroupMemberQualification? Qualification,
    IReadOnlyList<QuoteLine>? Items);

/// <summary>An estimate; the checkout decides again.</summary>
/// <param name="ReasonText"><c>null</c> when the friend counts.</param>
public sealed record GroupMemberQualification(GroupQualification Status, string? ReasonText);

/// <param name="CurrentTier">The highest tier that is reached.</param>
/// <param name="NextTier">The lowest tier that is not.</param>
public sealed record GroupReward(int QualifyingMembers, GroupCurrentTier? CurrentTier, GroupNextTier? NextTier);

/// <param name="NoteText">Why a reached instant reward is 0, otherwise <c>null</c>.</param>
public sealed record GroupCurrentTier(int QualifyingMembers, string Text, long EstimatedAmount, RewardKind Kind, string? NoteText);

public sealed record GroupNextTier(int QualifyingMembers, string Text, int MembersNeeded);

/// <summary>Goods only, before delivery, promo code and credit.</summary>
public sealed record GroupTotals(long Subtotal, long EstimatedTotal);

/// <summary>An item of <c>GET /group-orders/mine</c>.</summary>
public sealed record GroupOrderSummary(
    Guid Id,
    string CampaignTitle,
    string OrganiserFirstName,
    GroupMemberRole ViewerRole,
    GroupOrderStatus Status,
    int MemberCount,
    DateTime ExpiresAt,
    int SecondsRemaining,
    DateTime CreatedAt);

/// <summary>
/// What anybody with the link may know about a group (08 §8), also when it is closed. It promises the reward even when the organiser's
/// limit is reached (P5 spec Q20).
/// </summary>
/// <param name="MemberCount">Without the organiser.</param>
/// <param name="IsFull">Nobody can join until somebody leaves.</param>
/// <param name="SecondsRemaining">Rounded up; 0 when the group is not open.</param>
public sealed record GroupInvitePreview(
    GroupOrderStatus Status,
    string OrganiserFirstName,
    string CampaignTitle,
    string ParticipationRuleText,
    string RewardText,
    string? InviteeRewardText,
    int MemberCount,
    bool IsFull,
    DateTime ExpiresAt,
    int SecondsRemaining);

/// <param name="Code">The invite code as typed.</param>
public sealed record GetGroupInviteQuery(string Code);

/// <summary>Another person's group, and a group the caller left, is not found.</summary>
public sealed record GetGroupOrderQuery(Guid CustomerId, Guid GroupOrderId);

/// <param name="Status">A <see cref="GroupOrderStatus"/> name as typed.</param>
public sealed record ListMyGroupOrdersQuery(Guid CustomerId, string? Status = null, int Page = 1, int PageSize = Paging.DefaultPageSize)
{
    public GroupOrderStatus? StatusFilter => GroupOrderStatusFilter.TryParse(Status, out var status) ? status : null;
}

/// <summary>The <c>status</c> filter: case-insensitive names only (no numbers).</summary>
public static class GroupOrderStatusFilter
{
    public static bool TryParse(string? value, out GroupOrderStatus? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        foreach (var candidate in Enum.GetValues<GroupOrderStatus>())
        {
            if (string.Equals(candidate.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                status = candidate;
                return true;
            }
        }

        return false;
    }
}
