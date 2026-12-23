using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;
using static Zebda.Domain.Tests.Gamification.CampaignTestData;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>P5 B1 AC 3 and 4: every <c>rules.*</c> row of the validation table at its limits, and the three warnings.</summary>
public class CampaignRulesValidationTests
{
    private const string Required = "هذا الجزء من قواعد الحملة مطلوب";
    private const string InvalidValue = "القيمة غير صحيحة";
    private const string MinSubtotalText = "الحد الأدنى لمنتجات الصديق يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه";
    private const string NotNeeded = "هذه القاعدة لا تحتاج منتجات أو أقسام";
    private const string TooMany = "الحد الأقصى 100 عنصر";
    private const string Duplicate = "العنصر مكرر في الاختيار";
    private const string PercentRange = "النسبة يجب أن تكون بين 0.01% و100%";
    private const string FixedRange = "المبلغ يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه";
    private const string CreditDays = "صلاحية الرصيد يجب أن تكون بين 1 و3650 يوم";
    private const string Products = "rules.participation.eligibleProductIds";
    private const string Categories = "rules.participation.eligibleCategoryIds";
    private const string Tiers = "rules.organiserReward.tiers";

    private static readonly GroupOrderCampaignType Type = new();

    private static CampaignRulesCheck Check(CampaignRules rules, CampaignContext? context = null) => Type.Validate(rules, context ?? Context);

    /// <summary>Exactly this one error.</summary>
    private static void Fails(CampaignRules rules, string path, string text, CampaignContext? context = null) =>
        Check(rules, context).Errors.ShouldBe([new FieldError(path, text)]);

    private static void Passes(CampaignRules rules, CampaignContext? context = null) => Check(rules, context).Errors.ShouldBeEmpty();

    /// <summary>The two limits pass, one step outside fails.</summary>
    private static void Range(Func<long, CampaignRules> rules, long min, long max, string path, string text)
    {
        Passes(rules(min));
        Passes(rules(max));
        Fails(rules(min - 1), path, text);
        Fails(rules(max + 1), path, text);
    }

    private static Guid[] Ids(int count) => Enumerable.Range(0, count).Select(_ => Guid.CreateVersion7()).ToArray();

    private static CampaignRules Eligible(Guid[] products, Guid[] categories) =>
        Example().Participation(p => p with { Rule = ParticipationRule.EligibleProducts, EligibleProductIds = products, EligibleCategoryIds = categories });

    private static CampaignRules OneTier(long value, RewardValueType type) =>
        Example().Reward(r => r with { ValueType = type, Tiers = [Tier(1, value)] });

    [Fact]
    public void TheTwoGoldenCampaigns_AreValid()
    {
        Type.Type.ShouldBe(CampaignType.GroupOrder);
        Passes(Example());
        Passes(Golden2());
        Passes(Example() with { InviteeReward = null });
    }

    [Fact]
    public void NullSectionsAndLists_AreReportedWithTheirPath()
    {
        Fails(Example() with { Participation = null! }, "rules.participation", Required);
        Fails(Example() with { Eligibility = null! }, "rules.eligibility", Required);
        Fails(Example() with { Group = null! }, "rules.group", Required);
        Fails(Example() with { OrganiserReward = null! }, "rules.organiserReward", Required);
        Fails(Example().Participation(p => p with { EligibleProductIds = null! }), Products, Required);
        Fails(Example().Participation(p => p with { EligibleCategoryIds = null! }), Categories, Required);
        Fails(Eligible(null!, []), Products, Required);
        Fails(Example().Reward(r => r with { Tiers = null! }), Tiers, Required);
        Check(new CampaignRules { Version = 1, Participation = null!, Eligibility = null!, Group = null!, OrganiserReward = null!, Stackable = true })
            .Errors.Select(e => e.Field).ShouldBe(["rules.participation", "rules.eligibility", "rules.group", "rules.organiserReward"], ignoreOrder: true);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void AnotherVersion_IsTheOnlyError(int version) =>
        Fails(Example() with { Version = version, Participation = null!, OrganiserReward = null! }, "rules.version", "إصدار قواعد الحملة غير مدعوم");

    [Fact]
    public void UndefinedEnums_AreValueErrors()
    {
        Fails(Example().Participation(p => p with { Rule = (ParticipationRule)9 }), "rules.participation.rule", InvalidValue);
        Fails(Example().Eligibility(e => e with { Invitees = (InviteeEligibility)9 }), "rules.eligibility.invitees", InvalidValue);
        Fails(Example().Reward(r => r with { Kind = (OrganiserRewardKind)9 }), "rules.organiserReward.kind", InvalidValue);
        Fails(Example().Reward(r => r with { ValueType = (RewardValueType)9 }), "rules.organiserReward.valueType", InvalidValue);
        Fails(Example().Reward(r => r with { Basis = (RewardBasis)(-1) }), "rules.organiserReward.basis", InvalidValue);
        Fails(Example().Invitee(i => i with { ValueType = (RewardValueType)9 }), "rules.inviteeReward.valueType", InvalidValue);
    }

    [Fact]
    public void MinMemberSubtotal_MayBeZero_OnlyWhenTheRuleDoesNotUseIt()
    {
        const string Path = "rules.participation.minMemberSubtotal";
        var noCap = Example().Group(g => g with { MaxMemberSubtotal = null });
        Range(v => noCap.Participation(p => p with { MinMemberSubtotal = v }), 1, 100_000_000, Path, MinSubtotalText);
        Range(v => noCap.Participation(p => p with { Rule = ParticipationRule.CopyOrganiserCart, MinMemberSubtotal = v }), 0, 100_000_000, Path, MinSubtotalText);
        Range(v => Eligible(Ids(1), []).Participation(p => p with { MinMemberSubtotal = v }), 0, 100_000_000, Path, MinSubtotalText);
    }

    [Fact]
    public void EligibleProducts_NeedsOneToAHundredDistinctItemsPerList()
    {
        Fails(Eligible([], []), Products, "اختر منتجاً أو قسماً واحداً على الأقل");
        Passes(Eligible(Ids(1), []));
        Passes(Eligible([], Ids(1)));
        Passes(Eligible(Ids(100), Ids(100)));
        Fails(Eligible(Ids(101), []), Products, TooMany);
        Fails(Eligible([], Ids(101)), Categories, TooMany);
        var id = Guid.CreateVersion7();
        Fails(Eligible([id, id], []), Products, Duplicate);
        Fails(Eligible([], [id, id]), Categories, Duplicate);
        Passes(Eligible([id], [id]));
    }

    [Theory]
    [InlineData(ParticipationRule.CopyOrganiserCart)]
    [InlineData(ParticipationRule.MinMemberSubtotal)]
    public void OtherRules_TakeNoProductsOrCategories(ParticipationRule rule)
    {
        var rules = Example().Participation(p => p with { Rule = rule });
        Passes(rules);
        Fails(rules.Participation(p => p with { EligibleProductIds = Ids(1) }), Products, NotNeeded);
        Fails(rules.Participation(p => p with { EligibleCategoryIds = Ids(1) }), Categories, NotNeeded);
    }

    [Fact]
    public void Counts_HaveTheirRanges()
    {
        Range(v => Example().Participation(p => p with { MinEligibleQuantity = (int)v }), 1, 999, "rules.participation.minEligibleQuantity", "الكمية يجب أن تكون بين 1 و999");
        Range(v => Example().Eligibility(e => e with { MaxRewardedGroupsPerOrganiser = (int)v }), 1, 1000, "rules.eligibility.maxRewardedGroupsPerOrganiser", "عدد الطلبات المكافأة يجب أن يكون بين 1 و1000");
        Range(v => Example().Eligibility(e => e with { PeriodDays = (int)v }), 1, 365, "rules.eligibility.periodDays", "المدة يجب أن تكون بين 1 و365 يوم");
        Range(v => Example().Eligibility(e => e with { MaxTimesSamePairRewarded = (int)v }), 1, 1000, "rules.eligibility.maxTimesSamePairRewarded", "عدد المرات يجب أن يكون بين 1 و1000");
    }

    [Fact]
    public void JoinWindow_IsFifteenMinutesToSevenDays_AndFitsInTheCampaign()
    {
        const string Path = "rules.group.joinWindowMinutes";
        CampaignRules Window(long minutes) => Example().Group(g => g with { JoinWindowMinutes = (int)minutes });

        Range(Window, 15, 10_080, Path, "مدة الطلب الجماعي يجب أن تكون بين 15 دقيقة و7 أيام");
        Passes(Window(120), Context with { Duration = TimeSpan.FromMinutes(120) });
        Fails(Window(120), Path, "مدة الطلب الجماعي أطول من مدة الحملة", Context with { Duration = TimeSpan.FromMinutes(120) - Microsecond });
        Passes(Window(10_080), Context with { Duration = null });
    }

    [Fact]
    public void Group_Limits()
    {
        CampaignRules Members(long max) => Example().Group(g => g with { MaxMembers = (int)max }).Reward(r => r with { Tiers = [Tier(1, 500)] });
        Range(Members, 1, 20, "rules.group.maxMembers", "عدد الأصدقاء يجب أن يكون بين 1 و20");

        const string Cap = "rules.group.maxMemberSubtotal";
        CampaignRules Capped(long? cap, long min = 1) => Example().Group(g => g with { MaxMemberSubtotal = cap }).Participation(p => p with { MinMemberSubtotal = min });
        Range(v => Capped(v), 1, 100_000_000, Cap, "الحد الأقصى لمنتجات الصديق يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه");
        Passes(Capped(null));
        Passes(Capped(5000, 5000));
        Fails(Capped(4999, 5000), Cap, "الحد الأقصى لمنتجات الصديق أقل من الحد الأدنى المطلوب منه");
        Passes(Capped(4999, 5000).Participation(p => p with { Rule = ParticipationRule.CopyOrganiserCart }));

        Range(
            v => Example().Group(g => g with { MinQualifyingMembersToCheckout = (int)v }),
            0,
            5,
            "rules.group.minQualifyingMembersToCheckout",
            "العدد يجب أن يكون بين 0 والحد الأقصى للأصدقاء");
    }

    [Fact]
    public void Tiers_AreNotEmpty_AndAscendInMembersAndValue()
    {
        CampaignRules With(params RewardTier[] tiers) => Example().Reward(r => r with { Tiers = tiers });

        Fails(With(), Tiers, "أضف شريحة مكافأة واحدة على الأقل");
        Passes(With(Tier(1, 500)));
        Passes(With(Tier(4, 500), Tier(5, 501)));
        Fails(With(Tier(0, 500)), $"{Tiers}[0].qualifyingMembers", "عدد الأصدقاء يجب أن يكون 1 على الأقل");
        Fails(With(Tier(2, 500), Tier(2, 600)), $"{Tiers}[1].qualifyingMembers", "عدد الأصدقاء يجب أن يزيد من شريحة لأخرى");
        Fails(With(Tier(2, 500), Tier(6, 600)), $"{Tiers}[1].qualifyingMembers", "عدد الأصدقاء أكبر من الحد الأقصى للأصدقاء في الطلب");
        Fails(With(Tier(1, 500), Tier(2, 500)), $"{Tiers}[1].value", "قيمة المكافأة يجب أن تزيد من شريحة لأخرى");
    }

    [Fact]
    public void RewardValues_HaveTheRangeOfTheirType()
    {
        var full = Context with { MaxDiscountBp = 10_000 };
        const string Organiser = "rules.organiserReward.tiers[0].value";
        const string Invitee = "rules.inviteeReward.value";
        CampaignRules Friend(long value, RewardValueType type, bool enabled) =>
            Example().Invitee(_ => new InviteeReward { Enabled = enabled, ValueType = type, Value = value, CreditExpiryDays = 30 });

        foreach (var (rules, path) in new (Func<long, RewardValueType, CampaignRules>, string)[]
        {
            (OneTier, Organiser), ((v, t) => Friend(v, t, true), Invitee), ((v, t) => Friend(v, t, false), Invitee),
        })
        {
            Passes(rules(1, RewardValueType.Percent), full);
            Passes(rules(10_000, RewardValueType.Percent), full);
            Fails(rules(0, RewardValueType.Percent), path, PercentRange, full);
            Fails(rules(10_001, RewardValueType.Percent), path, PercentRange, full);
            Passes(rules(1, RewardValueType.Fixed), full);
            Passes(rules(100_000_000, RewardValueType.Fixed), full);
            Fails(rules(0, RewardValueType.Fixed), path, FixedRange, full);
            Fails(rules(100_000_001, RewardValueType.Fixed), path, FixedRange, full);
        }

        var over = "النسبة أكبر من سقف الخصومات الحالي (12.5%)";
        var cap = Context with { MaxDiscountBp = 1250 };
        Passes(OneTier(1250, RewardValueType.Percent), cap);
        Fails(OneTier(1251, RewardValueType.Percent), Organiser, over, cap);
        Fails(OneTier(1251, RewardValueType.Percent).Reward(r => r with { Kind = OrganiserRewardKind.Credit }), Organiser, over, cap);
        Passes(OneTier(1251, RewardValueType.Fixed), cap);
        Passes(Friend(1250, RewardValueType.Percent, true), cap);
        Fails(Friend(1251, RewardValueType.Percent, true), Invitee, over, cap);
        Passes(Friend(1251, RewardValueType.Percent, false), cap);
    }

    [Fact]
    public void AmountAndExpiry_HaveTheirRanges()
    {
        Range(v => Example().Reward(r => r with { MaxAmount = v }), 1, 100_000_000, "rules.organiserReward.maxAmount", "الحد الأقصى للمكافأة يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه");
        Range(v => Example().Reward(r => r with { CreditExpiryDays = (int)v }), 1, 3650, "rules.organiserReward.creditExpiryDays", CreditDays);
        Range(v => Example().Invitee(i => i with { CreditExpiryDays = (int)v }), 1, 3650, "rules.inviteeReward.creditExpiryDays", CreditDays);
    }

    [Fact]
    public void SeveralErrors_ComeBackTogether()
    {
        var rules = Example()
            .Participation(p => p with { MinMemberSubtotal = 0 })
            .Eligibility(e => e with { PeriodDays = 0 })
            .Group(g => g with { MaxMembers = 0 })
            .Reward(r => r with { MaxAmount = 0, Tiers = [Tier(1, 500), Tier(1, 400)] });

        Check(rules).Errors.Select(e => e.Field).ShouldBe(
            [
                "rules.participation.minMemberSubtotal", "rules.eligibility.periodDays", "rules.group.maxMembers", "rules.organiserReward.maxAmount",
                $"{Tiers}[1].qualifyingMembers", $"{Tiers}[1].value",
            ],
            ignoreOrder: true);
    }

    [Fact]
    public void Warnings_AppearOnlyInTheirCase_AndInOrder()
    {
        const string Cap = "أعلى شريحة مع عرض تلقائي معتاد (10%) تتجاوز سقف الخصومات (21.99%)، وقد يحصل العميل على خصم أقل من المعلن";
        const string Copy = "الحد الأقصى لمنتجات الصديق أقل من الحد الأدنى للطلب، وقد لا يستطيع إضافة نفس منتجات صاحب الطلب";
        const string Trimmed = "أعلى شريحة أكبر من الحد الأقصى للمكافأة، فلن تُصرف كاملة";
        var low = Context with { MaxDiscountBp = 2199 };

        Check(Example()).Warnings.ShouldBeEmpty();
        Check(Example(), Context with { MaxDiscountBp = 2200 }).Warnings.ShouldBeEmpty();
        Check(Example(), low).Warnings.ShouldBe([Cap]);
        Check(Example() with { Stackable = false }, low).Warnings.ShouldBeEmpty();
        Check(Example().Reward(r => r with { Kind = OrganiserRewardKind.Credit }), low).Warnings.ShouldBeEmpty();

        CampaignRules CopyCart(long? cap) => Example().Participation(p => p with { Rule = ParticipationRule.CopyOrganiserCart }).Group(g => g with { MaxMemberSubtotal = cap });
        Check(CopyCart(14_999)).Warnings.ShouldBe([Copy]);
        Check(CopyCart(15_000)).Warnings.ShouldBeEmpty();
        Check(CopyCart(null)).Warnings.ShouldBeEmpty();
        Check(Example().Group(g => g with { MaxMemberSubtotal = 14_999 })).Warnings.ShouldBeEmpty();
        Check(CopyCart(14_999), low).Warnings.ShouldBe([Cap, Copy]);

        Check(OneTier(15_001, RewardValueType.Fixed)).Warnings.ShouldBe([Trimmed]);
        Check(OneTier(15_000, RewardValueType.Fixed)).Warnings.ShouldBeEmpty();
        Check(OneTier(15_001, RewardValueType.Fixed), low).Warnings.ShouldBe([Trimmed]);
        Check(CopyCart(14_999).Reward(r => r with { MaxAmount = 0 })).Warnings.ShouldBeEmpty();
    }

    [Fact]
    public void Rules_AreEqualByContentAndOrder()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        Example().ShouldBe(Example());
        Example().GetHashCode().ShouldBe(Example().GetHashCode());
        Eligible([a, b], []).ShouldBe(Eligible([a, b], []));
        Eligible([a, b], []).ShouldNotBe(Eligible([b, a], []));
        Eligible([a], []).ShouldNotBe(Eligible([], [a]));
        Eligible(null!, []).ShouldNotBe(Eligible([], []));
        Example().ShouldNotBe(Example().Reward(r => r with { Tiers = [Tier(1, 500)] }));
        Example().ShouldNotBe(Example() with { InviteeReward = null });
    }
}
