using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>What the Gamification tables say about a group; <see cref="GroupPricer"/> adds what the other modules know.</summary>
/// <param name="Rules">The group's snapshot of the campaign rules.</param>
/// <param name="Template">Empty unless the rule is <see cref="ParticipationRule.CopyOrganiserCart"/>.</param>
/// <param name="People">The organiser first, then the active members by <see cref="GroupPerson.JoinedAt"/>, then <see cref="GroupPerson.MemberId"/>.</param>
public sealed record GroupData(
    Guid GroupOrderId,
    Guid CampaignId,
    CampaignRules Rules,
    IReadOnlyList<TemplateItem> Template,
    IReadOnlyList<GroupPerson> People,
    GroupHistory History);

/// <param name="DeviceHash"><c>null</c> = unknown. Personal data: never logged, never shown to customers.</param>
/// <param name="Items">By <see cref="GroupItem.AddedAt"/>, then <see cref="GroupItem.VariantId"/>.</param>
public sealed record GroupPerson(
    Guid MemberId,
    Guid CustomerId,
    GroupMemberRole Role,
    JoinChannel JoinedVia,
    DateTimeOffset JoinedAt,
    string? DeviceHash,
    IReadOnlyList<GroupItem> Items);

/// <summary>
/// Earlier groups. A <b>rewarded</b> group has at least one reward, of any beneficiary, that is not <c>Void</c> or <c>Reversed</c>
/// (D-073). Keys are customer ids; a missing key = 0.
/// </summary>
/// <param name="RewardedGroupsInPeriod">Rewarded groups of this organiser in this campaign, closed in the last <c>periodDays</c>.</param>
/// <param name="CountedBefore">Members who qualified in a checked-out group of any campaign, whatever happened to its rewards.</param>
/// <param name="TimesRewardedWithOrganiser">Rewarded groups of this campaign, whoever of the two organised them (D-067).</param>
/// <param name="WebJoinsFromOneIp">The most web joins from one IP to this organiser's groups in the 10 minutes ending with a member's own web join.</param>
public sealed record GroupHistory(
    int RewardedGroupsInPeriod,
    IReadOnlySet<Guid> CountedBefore,
    IReadOnlyDictionary<Guid, int> TimesRewardedWithOrganiser,
    int WebJoinsFromOneIp);
