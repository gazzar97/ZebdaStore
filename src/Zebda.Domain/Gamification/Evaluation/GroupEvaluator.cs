using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Domain.Gamification.Evaluation;

/// <summary>
/// The decision about a group (08 §4, §5), from facts only: the estimate, the checkout and the simulator give the same answer for the
/// same input. It does not know the campaign's budget, because an open group is always honoured (08 §3.3).
/// </summary>
public static class GroupEvaluator
{
    public static GroupEvaluation Evaluate(GroupEvaluationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var noReward = NoReward(input);
        var signals = new List<FraudSignal>();
        var countedDevices = new HashSet<string>();
        var members = new List<MemberEvaluation>();
        foreach (var member in input.Members.OrderBy(m => m.JoinedAt).ThenBy(m => m.MemberId))
        {
            var evaluation = Member(input, member, signals, countedDevices);

            // Q16, default «yes»: a friend who counts is paid also when no tier is reached. For «no», the tier must be known here.
            var isPaid = evaluation.Qualifies && noReward is null;
            members.Add(isPaid ? evaluation with { Credit = FriendCredit(input.Rules.InviteeReward, evaluation.ItemsSubtotal) } : evaluation);
        }

        var manyWebJoins = input.WebJoinsFromOneIp > input.Limits.MaxWebJoinsPerIp;
        if (manyWebJoins)
        {
            signals.Add(new(FraudSignalType.ManyWebJoinsFromOneIp, null));
        }

        var count = Math.Min(members.Count(m => m.Qualifies), input.Rules.Group.MaxMembers);
        var tiers = noReward is null ? input.Rules.OrganiserReward.Tiers : [];
        return new(
            members,
            count,
            count >= input.Rules.Group.MinQualifyingMembersToCheckout,
            noReward,
            tiers.LastOrDefault(t => t.QualifyingMembers <= count),
            tiers.FirstOrDefault(t => t.QualifyingMembers > count),
            signals,
            manyWebJoins || signals.Count >= input.Limits.SignalsToFlag);
    }

    /// <summary>The limit first: it still holds after the account is unblocked, so the friends' notice must not disappear (08 §4.4).</summary>
    private static NoRewardReason? NoReward(GroupEvaluationInput input) =>
        input.Organiser.RewardedGroupsInPeriod >= input.Rules.Eligibility.MaxRewardedGroupsPerOrganiser ? NoRewardReason.OrganiserLimitReached
        : input.Organiser.IsAccountInactive ? NoRewardReason.OrganiserInactive
        : null;

    /// <summary>
    /// The first failing check gives the reason. What a friend cannot repair comes before participation, so nobody is told to add
    /// products and then refused. The phone shared with another member comes last: only a member who counts takes its place (D-069).
    /// </summary>
    private static MemberEvaluation Member(GroupEvaluationInput input, MemberFacts member, List<FraudSignal> signals, HashSet<string> countedDevices)
    {
        var lines = member.Lines.Where(l => !l.HasIssue).ToList();
        var (participation, missing) = Participation(input, lines);

        // Both device checks are made for every member, because a signal is useful also when an earlier check already failed.
        var sharesWithOrganiser = member.DeviceHash is not null && member.DeviceHash == input.Organiser.DeviceHash;
        if (sharesWithOrganiser)
        {
            signals.Add(new(FraudSignalType.DeviceSharedWithOrganiser, member.MemberId));
        }

        var tooManyAccounts = member.DeviceHash is not null && member.AccountsOnDevice > input.Limits.MaxAccountsPerDevice;
        if (tooManyAccounts)
        {
            signals.Add(new(FraudSignalType.TooManyAccountsOnDevice, member.MemberId));
        }

        var reason = Account(input.Rules.Eligibility, member)
            ?? (sharesWithOrganiser ? DisqualificationReason.DeviceSharedWithOrganiser
                : tooManyAccounts ? DisqualificationReason.TooManyAccountsOnDevice
                : participation);
        if (reason is null && member.DeviceHash is { } device && !countedDevices.Add(device))
        {
            reason = DisqualificationReason.DeviceSharedWithMember;
            signals.Add(new(FraudSignalType.DeviceSharedWithMember, member.MemberId));
        }

        return new(member.MemberId, reason, reason == DisqualificationReason.ParticipationNotMet ? missing : 0, lines.Sum(l => l.LineSubtotal), Credit: 0);
    }

    private static DisqualificationReason? Account(EligibilityRules rules, MemberFacts member)
    {
        if (member.IsAccountInactive)
        {
            return DisqualificationReason.AccountInactive;
        }

        if (rules.Invitees == InviteeEligibility.NewCustomersOnly)
        {
            if (member.HasDeliveredOrder)
            {
                return DisqualificationReason.HasDeliveredOrder;
            }

            if (member.CountedBefore)
            {
                return DisqualificationReason.CountedBefore;
            }
        }

        return member.TimesRewardedWithOrganiser >= rules.MaxTimesSamePairRewarded ? DisqualificationReason.PairLimitReached : null;
    }

    /// <summary>08 §4.2, with lines that can be ordered. What is missing is piastres, pieces or template lines.</summary>
    private static (DisqualificationReason? Reason, long Missing) Participation(GroupEvaluationInput input, List<MemberLine> lines)
    {
        var rules = input.Rules.Participation;
        var missing = rules.Rule switch
        {
            ParticipationRule.MinMemberSubtotal => rules.MinMemberSubtotal - lines.Sum(l => l.LineSubtotal),
            ParticipationRule.EligibleProducts => rules.MinEligibleQuantity - lines.Where(l => IsEligible(rules, l)).Sum(l => (long)l.Quantity),
            _ => MissingFromTemplate(input.Template, lines),
        };
        return missing switch
        {
            null => (DisqualificationReason.TemplateUnavailable, 0),
            > 0 => (DisqualificationReason.ParticipationNotMet, missing.Value),
            _ => (null, 0),
        };
    }

    private static bool IsEligible(ParticipationRules rules, MemberLine line) =>
        rules.EligibleProductIds.Contains(line.ProductId) || line.CategoryPath.Any(rules.EligibleCategoryIds.Contains);

    /// <summary>How many available template lines the member has too few of; <c>null</c> when none is available.</summary>
    private static long? MissingFromTemplate(IReadOnlyList<TemplateLine> template, List<MemberLine> lines)
    {
        var available = template.Where(t => t.IsAvailable).ToList();
        return available.Count == 0
            ? null
            : available.Count(t => lines.Where(l => l.VariantId == t.VariantId).Sum(l => (long)l.Quantity) < t.Quantity);
    }

    /// <summary>A percentage is of the friend's items before promotions and promo code; only the organiser's basis is after them.</summary>
    private static long FriendCredit(InviteeReward? reward, long itemsSubtotal) => reward is not { Enabled: true } ? 0
        : reward.ValueType == RewardValueType.Fixed ? reward.Value
        : BasisPoints.HalfUp(itemsSubtotal, (int)reward.Value);
}
