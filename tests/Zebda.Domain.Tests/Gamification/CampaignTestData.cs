using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>The two golden campaigns of the Task Spec and short ways to change one part of them.</summary>
internal static class CampaignTestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    public static readonly TimeSpan Microsecond = TimeSpan.FromMicroseconds(1);
    public static readonly CampaignContext Context = new(TimeSpan.FromDays(30), MaxDiscountBp: 3000, MinOrder: 15_000);

    /// <summary>The 08 §3 example.</summary>
    public static CampaignRules Example() => new()
    {
        Version = 1,
        Participation = new() { Rule = ParticipationRule.MinMemberSubtotal, MinMemberSubtotal = 10_000, EligibleProductIds = [], EligibleCategoryIds = [], MinEligibleQuantity = 1 },
        Eligibility = new() { Invitees = InviteeEligibility.AnyCustomer, MaxRewardedGroupsPerOrganiser = 3, PeriodDays = 30, MaxTimesSamePairRewarded = 2 },
        Group = new() { JoinWindowMinutes = 120, MaxMembers = 5, MaxMemberSubtotal = 100_000, MinQualifyingMembersToCheckout = 0 },
        OrganiserReward = new()
        {
            Kind = OrganiserRewardKind.Instant,
            ValueType = RewardValueType.Percent,
            Basis = RewardBasis.GroupSubtotal,
            Tiers = [Tier(1, 500), Tier(2, 800), Tier(4, 1200)],
            MaxAmount = 15_000,
            CreditExpiryDays = 90,
        },
        InviteeReward = new() { Enabled = false, ValueType = RewardValueType.Fixed, Value = 2000, CreditExpiryDays = 30 },
        Stackable = true,
    };

    public static CampaignRules Golden2() => new()
    {
        Version = 1,
        Participation = new() { Rule = ParticipationRule.EligibleProducts, MinMemberSubtotal = 0, EligibleProductIds = [Guid.CreateVersion7()], EligibleCategoryIds = [], MinEligibleQuantity = 3 },
        Eligibility = new() { Invitees = InviteeEligibility.NewCustomersOnly, MaxRewardedGroupsPerOrganiser = 1, PeriodDays = 30, MaxTimesSamePairRewarded = 1 },
        Group = new() { JoinWindowMinutes = 90, MaxMembers = 1, MaxMemberSubtotal = null, MinQualifyingMembersToCheckout = 1 },
        OrganiserReward = new()
        {
            Kind = OrganiserRewardKind.Credit,
            ValueType = RewardValueType.Percent,
            Basis = RewardBasis.OrganiserItemsSubtotal,
            Tiers = [Tier(1, 1000)],
            MaxAmount = 5050,
            CreditExpiryDays = 90,
        },
        InviteeReward = new() { Enabled = true, ValueType = RewardValueType.Fixed, Value = 2000, CreditExpiryDays = 30 },
        Stackable = false,
    };

    public static RewardTier Tier(int members, long value) => new() { QualifyingMembers = members, Value = value };

    public static CampaignRules Participation(this CampaignRules rules, Func<ParticipationRules, ParticipationRules> change) => rules with { Participation = change(rules.Participation) };

    public static CampaignRules Eligibility(this CampaignRules rules, Func<EligibilityRules, EligibilityRules> change) => rules with { Eligibility = change(rules.Eligibility) };

    public static CampaignRules Group(this CampaignRules rules, Func<GroupRules, GroupRules> change) => rules with { Group = change(rules.Group) };

    public static CampaignRules Reward(this CampaignRules rules, Func<OrganiserReward, OrganiserReward> change) => rules with { OrganiserReward = change(rules.OrganiserReward) };

    public static CampaignRules Invitee(this CampaignRules rules, Func<InviteeReward, InviteeReward> change) => rules with { InviteeReward = change(rules.InviteeReward!) };

    public static CampaignValues Values(DateTimeOffset? startsAt = null, DateTimeOffset? endsAt = null, CampaignRules? rules = null) =>
        new("حملة الشتاء", "اطلب مع صحابك", "وفر أكتر", null, startsAt ?? Now.AddDays(-1), endsAt ?? Now.AddDays(30), 10, null, rules ?? Example());

    /// <summary>A campaign brought to <paramref name="status"/> through its own lifecycle; <paramref name="values"/> are its dates afterwards.</summary>
    public static Campaign In(CampaignStatus status, CampaignValues? values = null)
    {
        values ??= Values();
        var before = values.StartsAt.AddDays(-2);
        var campaign = Campaign.Create(CampaignType.GroupOrder, values, Guid.CreateVersion7(), before);
        if (status == CampaignStatus.Draft)
        {
            return campaign;
        }

        if (status == CampaignStatus.Ended)
        {
            campaign.End(before).Value.ShouldBeTrue();
            return campaign;
        }

        campaign.Activate(before).Value.ShouldBeTrue();
        if (status != CampaignStatus.Scheduled)
        {
            campaign.Activate(values.StartsAt).Value.ShouldBeTrue();
        }

        if (status == CampaignStatus.Paused)
        {
            campaign.Pause(values.StartsAt).Value.ShouldBeTrue();
        }

        campaign.Status.ShouldBe(status);
        return campaign;
    }

    public static void ShouldHave(this IReadOnlyList<FieldError> errors, string path, string text) =>
        errors.ShouldContain(new FieldError(path, text), string.Join(Environment.NewLine, errors));
}
