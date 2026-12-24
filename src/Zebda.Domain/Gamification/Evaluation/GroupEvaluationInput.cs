using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Domain.Gamification.Evaluation;

/// <summary>Everything the decision about a group needs; the caller loads it, so the decision itself reads nothing.</summary>
/// <param name="Rules">The group's snapshot of the campaign rules, already checked when the campaign was saved.</param>
/// <param name="Members">The active members without the organiser, in any order.</param>
/// <param name="Template">The organiser's copied cart; empty unless the rule is <see cref="ParticipationRule.CopyOrganiserCart"/>.</param>
/// <param name="WebJoinsFromOneIp">The most web joins from one IP to this organiser's groups within 10 minutes; 0 without web joins.</param>
public sealed record GroupEvaluationInput(
    CampaignRules Rules,
    OrganiserFacts Organiser,
    IReadOnlyList<MemberFacts> Members,
    IReadOnlyList<TemplateLine> Template,
    int WebJoinsFromOneIp,
    FraudLimits Limits);

/// <param name="IsAccountInactive">The account is blocked or being deleted (D-074).</param>
/// <param name="RewardedGroupsInPeriod">Rewarded groups of this organiser in the last <c>periodDays</c>.</param>
/// <param name="DeviceHash"><c>null</c> = unknown.</param>
public sealed record OrganiserFacts(bool IsAccountInactive, int RewardedGroupsInPeriod, string? DeviceHash);

/// <param name="IsAccountInactive">The account is blocked or being deleted (D-074).</param>
/// <param name="HasDeliveredOrder">Ever paid for a delivered order, also when it was returned later.</param>
/// <param name="CountedBefore">Counted in an earlier checked-out group of any campaign.</param>
/// <param name="TimesRewardedWithOrganiser">Rewarded groups of this campaign with the same two people, whoever organised them (D-067).</param>
/// <param name="DeviceHash"><c>null</c> = unknown; an unknown device never fails a check.</param>
/// <param name="AccountsOnDevice">Customers seen on the device in the last 30 days, this member included; 0 when unknown.</param>
public sealed record MemberFacts(
    Guid MemberId,
    DateTimeOffset JoinedAt,
    bool IsAccountInactive,
    bool HasDeliveredOrder,
    bool CountedBefore,
    int TimesRewardedWithOrganiser,
    string? DeviceHash,
    int AccountsOnDevice,
    IReadOnlyList<MemberLine> Lines);

/// <param name="CategoryPath">The product's category and all its ancestors, as in the quote.</param>
/// <param name="LineSubtotal">After the sale price, before promotions and promo code.</param>
/// <param name="HasIssue">The line cannot be ordered as it is, so it counts for nothing.</param>
public sealed record MemberLine(Guid VariantId, Guid ProductId, IReadOnlyList<Guid> CategoryPath, int Quantity, long LineSubtotal, bool HasIssue);

public sealed record TemplateLine(Guid VariantId, int Quantity, bool IsAvailable);

/// <summary>More than the first two is a signal; <paramref name="SignalsToFlag"/> signals mark the group for review (08 §4.3).</summary>
public sealed record FraudLimits(int MaxAccountsPerDevice, int MaxWebJoinsPerIp, int SignalsToFlag)
{
    public static readonly FraudLimits Default = new(3, 5, 2);
}
