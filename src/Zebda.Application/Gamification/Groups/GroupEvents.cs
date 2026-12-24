using System.Text.Json;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>Who did something in a group; the names are stored in the data of the events.</summary>
internal enum GroupActor
{
    /// <summary>The person the items belong to, the organiser with own items included.</summary>
    Member,
    Organiser,
}

/// <summary>The rows of <c>gamification_events</c> for the commands, with exactly the data of the Task Spec P5 B3a.</summary>
internal static class GroupEvents
{
    public static GamificationEvent Created(GroupOrder group, DateTimeOffset now) =>
        Create(GamificationEventType.GroupCreated, group, group.OrganiserId, new { lines = group.Items.Count }, now);

    public static GamificationEvent Joined(GroupOrder group, GroupOrderMember member, bool rejoined, DateTimeOffset now) =>
        Create(GamificationEventType.MemberJoined, group, member.CustomerId, new { joinedVia = member.JoinedVia.ToString(), rejoined }, now);

    /// <param name="lines">What the member had before the items were deleted.</param>
    public static GamificationEvent Left(GroupOrder group, GroupOrderMember member, int lines, DateTimeOffset now) =>
        Create(GamificationEventType.MemberLeft, group, member.CustomerId, new { lines }, now);

    /// <param name="lines">What the member had before the items were deleted.</param>
    public static GamificationEvent Removed(GroupOrder group, GroupOrderMember member, int lines, DateTimeOffset now) =>
        Create(GamificationEventType.MemberRemoved, group, member.CustomerId, new { lines }, now);

    public static GamificationEvent ItemsChanged(
        GroupOrder group, GroupOrderMember member, Guid variantId, int from, int to, GroupActor by, DateTimeOffset now) =>
        Create(GamificationEventType.ItemsChanged, group, member.CustomerId, new { variantId, from, to, by = by.ToString() }, now);

    /// <summary><c>members</c> does not count the organiser, like <c>maxMembers</c>.</summary>
    public static GamificationEvent Expired(GroupOrder group, DateTimeOffset now) =>
        Create(GamificationEventType.Expired, group, group.OrganiserId, new { members = group.ActiveMemberCount }, now);

    /// <inheritdoc cref="Expired"/>
    public static GamificationEvent Cancelled(GroupOrder group, GroupActor by, DateTimeOffset now) =>
        Create(GamificationEventType.Cancelled, group, group.OrganiserId, new { members = group.ActiveMemberCount, by = by.ToString() }, now);

    private static GamificationEvent Create(GamificationEventType type, GroupOrder group, Guid customerId, object data, DateTimeOffset now) =>
        GamificationEvent.Create(type, group.CampaignId, group.Id, customerId, JsonSerializer.Serialize(data), now);
}
