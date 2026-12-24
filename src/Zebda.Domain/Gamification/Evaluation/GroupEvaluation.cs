using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Domain.Gamification.Evaluation;

/// <summary>Who counts and what the group earns. The amount of the organiser's reward needs the finished quote.</summary>
/// <param name="Members">By <see cref="MemberFacts.JoinedAt"/>, then <see cref="MemberFacts.MemberId"/>.</param>
/// <param name="QualifyingMembers">At most <c>maxMembers</c>.</param>
/// <param name="HasEnoughMembers">Whether the group may be ordered.</param>
/// <param name="NoReward">Why nobody is rewarded, whoever counts (D-068).</param>
/// <param name="Tier"><c>null</c> = the organiser earns nothing.</param>
/// <param name="NextTier">The lowest tier that is not reached.</param>
/// <param name="ShouldFlag">For an admin to look at; it never changes a reward.</param>
public sealed record GroupEvaluation(
    IReadOnlyList<MemberEvaluation> Members,
    int QualifyingMembers,
    bool HasEnoughMembers,
    NoRewardReason? NoReward,
    RewardTier? Tier,
    RewardTier? NextTier,
    IReadOnlyList<FraudSignal> Signals,
    bool ShouldFlag);

/// <param name="Reason"><c>null</c> = the member counts.</param>
/// <param name="Missing">Only for <see cref="DisqualificationReason.ParticipationNotMet"/>: piastres, pieces or template lines, by the participation rule.</param>
/// <param name="ItemsSubtotal">Lines without an issue.</param>
/// <param name="Credit">The friend's own reward in piastres; 0 = none.</param>
public sealed record MemberEvaluation(Guid MemberId, DisqualificationReason? Reason, long Missing, long ItemsSubtotal, long Credit)
{
    public bool Qualifies => Reason is null;
}

/// <param name="MemberId"><c>null</c> for a signal about the whole group.</param>
public sealed record FraudSignal(FraudSignalType Type, Guid? MemberId);

/// <summary>In the order of the checks. The names are stored in <c>disqualification_reason</c> (05 §3.6), so they must not change.</summary>
public enum DisqualificationReason
{
    AccountInactive,
    HasDeliveredOrder,
    CountedBefore,
    PairLimitReached,
    DeviceSharedWithOrganiser,
    TooManyAccountsOnDevice,
    TemplateUnavailable,
    ParticipationNotMet,
    DeviceSharedWithMember,
}

public enum NoRewardReason
{
    OrganiserInactive,
    OrganiserLimitReached,
}

/// <summary>The names are stored in the data of <c>FraudSignal</c> events, so they must not change.</summary>
public enum FraudSignalType
{
    DeviceSharedWithOrganiser,
    TooManyAccountsOnDevice,
    DeviceSharedWithMember,
    ManyWebJoinsFromOneIp,
}
