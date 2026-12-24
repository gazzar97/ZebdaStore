using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>
/// Groups for the evaluator. Unless a test says otherwise: the 08 §3 example rules (tiers 1, 2 and 4, minimum 10,000, five members),
/// everybody on their own known phone, and friends who joined in the order B, C, D.
/// </summary>
internal static class EvaluationTestData
{
    public const string OrganiserPhone = "phone-a";
    public const string SharedPhone = "phone-shared";

    public static readonly Guid B = Id(0xB);
    public static readonly Guid C = Id(0xC);
    public static readonly Guid D = Id(0xD);

    public static readonly Guid Variant = Id(0x10);
    public static readonly Guid OtherVariant = Id(0x11);
    public static readonly Guid Product = Id(0x20);
    public static readonly Guid Category = Id(0x30);
    public static readonly Guid ParentCategory = Id(0x31);

    public static Guid Id(int number) => new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, (byte)number);

    public static MemberLine Line(long subtotal, int quantity = 1, Guid? variant = null, Guid? product = null, bool hasIssue = false, params Guid[] categories) =>
        new(variant ?? Variant, product ?? Product, categories, quantity, subtotal, hasIssue);

    /// <summary>A friend without any problem who added <paramref name="subtotal"/>; joined later the higher the id is.</summary>
    public static MemberFacts Friend(Guid id, long subtotal = 15_000) => new(
        id,
        CampaignTestData.Now.AddMinutes(id.ToByteArray()[^1]),
        IsAccountInactive: false,
        HasDeliveredOrder: false,
        CountedBefore: false,
        TimesRewardedWithOrganiser: 0,
        DeviceHash: "phone-" + id,
        AccountsOnDevice: 1,
        [Line(subtotal)]);

    public static IReadOnlyList<MemberFacts> Friends(int count) => [.. Enumerable.Range(1, count).Select(i => Friend(Id(i)))];

    public static GroupEvaluationInput Group(params IReadOnlyList<MemberFacts> members) =>
        new(CampaignTestData.Example(), new OrganiserFacts(IsAccountInactive: false, RewardedGroupsInPeriod: 0, OrganiserPhone), members, [], WebJoinsFromOneIp: 0, FraudLimits.Default);

    public static GroupEvaluationInput WithRules(this GroupEvaluationInput input, Func<CampaignRules, CampaignRules> change) => input with { Rules = change(input.Rules) };

    public static GroupEvaluationInput WithOrganiser(this GroupEvaluationInput input, Func<OrganiserFacts, OrganiserFacts> change) => input with { Organiser = change(input.Organiser) };

    public static GroupEvaluationInput FriendsGet(this GroupEvaluationInput input, RewardValueType type, long value) =>
        input.WithRules(r => r.Invitee(i => i with { Enabled = true, ValueType = type, Value = value }));

    public static GroupEvaluation Evaluate(this GroupEvaluationInput input) => new GroupOrderCampaignType().Evaluate(input);

    /// <summary><c>B counts</c>, <c>C ParticipationNotMet, missing 2000</c>, in the order of the result.</summary>
    public static string[] Members(this GroupEvaluation result) =>
        [.. result.Members.Select(m => $"{Name(m.MemberId)} {(m.Reason is { } reason ? reason : "counts")}{(m.Missing == 0 ? string.Empty : $", missing {m.Missing}")}")];

    /// <summary><c>1 counts, tier 500, next 2</c>.</summary>
    public static string Outcome(this GroupEvaluation result) =>
        $"{result.QualifyingMembers} counts, tier {result.Tier?.Value.ToString() ?? "none"}, next {result.NextTier?.QualifyingMembers.ToString() ?? "none"}";

    public static string[] SignalTexts(this GroupEvaluation result) => [.. result.Signals.Select(s => $"{s.Type} {(s.MemberId is { } id ? Name(id) : "group")}")];

    public static long[] Credits(this GroupEvaluation result) => [.. result.Members.Select(m => m.Credit)];

    private static string Name(Guid id) => id == B ? "B" : id == C ? "C" : id == D ? "D" : id.ToByteArray()[^1].ToString();
}
