using Zebda.Domain.Gamification.Campaigns;
using static Zebda.Domain.Tests.Gamification.CampaignTestData;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>P5 B1 AC 5: both golden texts, every branch of the summary table and the Arabic counts.</summary>
public class CampaignSummaryTests
{
    private const string Golden1Text =
        """
        كل صديق يضيف منتجات بقيمة 100 جنيه على الأقل يُحسب في المكافأة.
        يحصل صاحب الطلب على خصم فوري من قيمة الطلب الجماعي بعد الخصومات الأخرى: 5% مع صديق واحد، 8% مع صديقين، 12% مع 4 أصدقاء أو أكثر. تُطبق أعلى شريحة فقط.
        الحد الأقصى لمكافأة صاحب الطلب 150 جنيه لكل طلب جماعي.
        لا توجد مكافأة للأصدقاء.
        مدة الطلب الجماعي ساعتين، وينضم إليه 5 أصدقاء كحد أقصى.
        الحد الأقصى لقيمة منتجات كل صديق 1,000 جنيه.
        يمكن تأكيد الطلب بدون أصدقاء محسوبين، لكن بدون مكافأة.
        مكافأة صاحب الطلب على 3 طلبات جماعية كحد أقصى خلال 30 يوم. لا يُحسب نفس الشخصين معاً أكثر من مرتين خلال الحملة.
        يمكن جمع المكافأة مع العروض وأكواد الخصم، في حدود سقف الخصومات العام.
        """;

    private const string Golden2Text =
        """
        كل صديق جديد (ليس له طلب تم توصيله ولم يُحسب في طلب جماعي سابق) يضيف 3 قطع على الأقل من المنتجات المختارة يُحسب في المكافأة.
        يحصل صاحب الطلب بعد توصيل الطلب على رصيد مكافآت من قيمة منتجاته بعد الخصومات الأخرى: 10% مع صديق واحد. الرصيد صالح لمدة 90 يوم.
        الحد الأقصى لمكافأة صاحب الطلب 50.50 جنيه لكل طلب جماعي.
        كل صديق محسوب يحصل بعد توصيل الطلب على رصيد مكافآت 20 جنيه، صالح لمدة 30 يوم.
        مدة الطلب الجماعي 90 دقيقة، وينضم إليه صديق واحد كحد أقصى.
        لا يوجد حد أقصى لقيمة منتجات كل صديق.
        عدد الأصدقاء المحسوبين المطلوب لتأكيد الطلب: 1 على الأقل.
        مكافأة صاحب الطلب على طلب جماعي واحد كحد أقصى خلال 30 يوم. إذا وصل لهذا الحد، لا يحصل هو ولا أصدقاؤه على مكافأة حتى تمر هذه المدة على أقدم طلب تمت مكافأته. لا يُحسب نفس الشخصين معاً أكثر من مرة واحدة خلال الحملة.
        يمكن الجمع بين رصيد المكافآت والعروض وأكواد الخصم.
        """;

    private static string[] Lines(CampaignRules rules) => new GroupOrderCampaignType().Summarise(rules).Split('\n');

    [Fact]
    public void Golden1_TheExampleOf08() => string.Join('\n', Lines(Example())).ShouldBe(Golden1Text.ReplaceLineEndings("\n"));

    [Fact]
    public void Golden2_CreditForNewCustomers() => string.Join('\n', Lines(Golden2())).ShouldBe(Golden2Text.ReplaceLineEndings("\n"));

    [Fact]
    public void Friend_CopyOrganiserCart() =>
        Lines(Example().Participation(p => p with { Rule = ParticipationRule.CopyOrganiserCart }))[0]
            .ShouldBe("كل صديق يضيف نفس منتجات صاحب الطلب وبنفس الكميات على الأقل يُحسب في المكافأة.");

    [Fact]
    public void Reward_Fixed_HasNoBasis_AndTheLastTierBelowTheMaximumIsOpen()
    {
        CampaignRules Fixed(params RewardTier[] tiers) => Example().Reward(r => r with { ValueType = RewardValueType.Fixed, Tiers = tiers });

        Lines(Fixed(Tier(5, 2050)))[1].ShouldBe("يحصل صاحب الطلب على خصم فوري: 20.50 جنيه مع 5 أصدقاء.");
        Lines(Fixed(Tier(1, 2000)))[1].ShouldBe("يحصل صاحب الطلب على خصم فوري: 20 جنيه مع صديق واحد أو أكثر.");
        Lines(Fixed(Tier(1, 2000), Tier(5, 4000)))[1].ShouldBe("يحصل صاحب الطلب على خصم فوري: 20 جنيه مع صديق واحد، 40 جنيه مع 5 أصدقاء. تُطبق أعلى شريحة فقط.");
    }

    [Fact]
    public void Reward_CreditWithSeveralTiers_EndsWithTheTierNote() =>
        Lines(Example().Reward(r => r with { Kind = OrganiserRewardKind.Credit, ValueType = RewardValueType.Fixed, Tiers = [Tier(1, 100), Tier(5, 200)], CreditExpiryDays = 2 }))[1]
            .ShouldBe("يحصل صاحب الطلب بعد توصيل الطلب على رصيد مكافآت: 1 جنيه مع صديق واحد، 2 جنيه مع 5 أصدقاء. الرصيد صالح لمدة يومين. تُطبق أعلى شريحة فقط.");

    [Fact]
    public void Invitee_NoneOrDisabledOrPercent()
    {
        const string None = "لا توجد مكافأة للأصدقاء.";
        Lines(Example())[3].ShouldBe(None);
        Lines(Example() with { InviteeReward = null })[3].ShouldBe(None);
        Lines(Example().Invitee(i => i with { Enabled = true, ValueType = RewardValueType.Percent, Value = 1250, CreditExpiryDays = 1 }))[3]
            .ShouldBe("كل صديق محسوب يحصل بعد توصيل الطلب على رصيد مكافآت 12.5% من قيمة منتجاته، صالح لمدة يوم واحد.");
    }

    [Theory]
    [InlineData(10_080, "7 أيام")]
    [InlineData(1440, "يوم واحد")]
    [InlineData(1500, "25 ساعة")]
    [InlineData(60, "ساعة واحدة")]
    [InlineData(61, "61 دقيقة")]
    [InlineData(15, "15 دقيقة")]
    public void Duration_IsInWholeDaysElseHoursElseMinutes(int minutes, string expected) =>
        Lines(Example().Group(g => g with { JoinWindowMinutes = minutes }))[4].ShouldBe($"مدة الطلب الجماعي {expected}، وينضم إليه 5 أصدقاء كحد أقصى.");

    [Fact]
    public void LastLine_FollowsStackable_ExceptForCredit()
    {
        const string Credit = "يمكن الجمع بين رصيد المكافآت والعروض وأكواد الخصم.";
        Lines(Example() with { Stackable = false })[^1].ShouldBe("لا تُجمع المكافأة مع العروض أو أكواد الخصم، ويُطبق الأفضل للعميل.");
        Lines(Golden2() with { Stackable = true })[8..].ShouldBe([Credit]);
        Lines(Golden2() with { Stackable = false })[8..].ShouldBe([Credit]);
    }

    /// <summary>Over the limit the friends lose their reward too (D-068), which matters only when they have one.</summary>
    [Fact]
    public void Limits_MentionTheFriends_OnlyWhenTheyHaveAReward()
    {
        const string With = "مكافأة صاحب الطلب على 3 طلبات جماعية كحد أقصى خلال 30 يوم. إذا وصل لهذا الحد، لا يحصل هو ولا أصدقاؤه على مكافأة حتى تمر هذه المدة على أقدم طلب تمت مكافأته. لا يُحسب نفس الشخصين معاً أكثر من مرتين خلال الحملة.";
        const string Without = "مكافأة صاحب الطلب على 3 طلبات جماعية كحد أقصى خلال 30 يوم. لا يُحسب نفس الشخصين معاً أكثر من مرتين خلال الحملة.";
        Lines(Example().Invitee(i => i with { Enabled = true }))[7].ShouldBe(With);
        Lines(Example().Invitee(i => i with { Enabled = false }))[7].ShouldBe(Without);
        Lines(Example() with { InviteeReward = null })[7].ShouldBe(Without);
    }

    public static TheoryData<int, string[]> Counts => new()
    {
        { 1, ["صديق واحد", "يوم واحد", "ساعة واحدة", "دقيقة واحدة", "قطعة واحدة", "مرة واحدة", "طلب جماعي واحد", "منتج واحد"] },
        { 2, ["صديقين", "يومين", "ساعتين", "دقيقتين", "قطعتين", "مرتين", "طلبين جماعيين", "منتجين"] },
        { 3, ["3 أصدقاء", "3 أيام", "3 ساعات", "3 دقائق", "3 قطع", "3 مرات", "3 طلبات جماعية", "3 منتجات"] },
        { 10, ["10 أصدقاء", "10 أيام", "10 ساعات", "10 دقائق", "10 قطع", "10 مرات", "10 طلبات جماعية", "10 منتجات"] },
        { 11, ["11 صديق", "11 يوم", "11 ساعة", "11 دقيقة", "11 قطعة", "11 مرة", "11 طلب جماعي", "11 منتج"] },
        { 100, ["100 صديق", "100 يوم", "100 ساعة", "100 دقيقة", "100 قطعة", "100 مرة", "100 طلب جماعي", "100 منتج"] },
        { 103, ["103 أصدقاء", "103 أيام", "103 ساعات", "103 دقائق", "103 قطع", "103 مرات", "103 طلبات جماعية", "103 منتجات"] },
    };

    [Theory]
    [MemberData(nameof(Counts))]
    public void ArabicCounts(int n, string[] expected) =>
        new[]
        {
            ArabicCount.Friends(n), ArabicCount.Days(n), ArabicCount.Hours(n), ArabicCount.Minutes(n), ArabicCount.Pieces(n), ArabicCount.Times(n),
            ArabicCount.GroupOrders(n), ArabicCount.Products(n),
        }.ShouldBe(expected);

    [Theory]
    [InlineData(OrganiserRewardKind.Instant, RewardValueType.Percent, 500, "خصم 5%")]
    [InlineData(OrganiserRewardKind.Instant, RewardValueType.Percent, 1250, "خصم 12.5%")]
    [InlineData(OrganiserRewardKind.Instant, RewardValueType.Fixed, 5_000, "خصم 50 جنيه")]
    [InlineData(OrganiserRewardKind.Credit, RewardValueType.Percent, 500, "رصيد مكافآت 5%")]
    [InlineData(OrganiserRewardKind.Credit, RewardValueType.Fixed, 5_050, "رصيد مكافآت 50.50 جنيه")]
    public void Tier_IsShort(OrganiserRewardKind kind, RewardValueType type, long value, string expected) =>
        CampaignSummary.Tier(Example().OrganiserReward with { Kind = kind, ValueType = type }, new RewardTier { QualifyingMembers = 1, Value = value }).ShouldBe(expected);

    [Theory]
    [InlineData(1, "0.01%")]
    [InlineData(50, "0.5%")]
    [InlineData(500, "5%")]
    [InlineData(1205, "12.05%")]
    [InlineData(1250, "12.5%")]
    [InlineData(10_000, "100%")]
    public void Percentages(int basisPoints, string expected) => CampaignSummary.Percent(basisPoints).ShouldBe(expected);

    [Theory]
    [InlineData(5, "0.05 جنيه")]
    [InlineData(100, "1 جنيه")]
    [InlineData(5050, "50.50 جنيه")]
    [InlineData(100_000, "1,000 جنيه")]
    [InlineData(100_000_000, "1,000,000 جنيه")]
    public void Money_HasNoDecimalsWhenWhole(long piastres, string expected)
    {
        // The API's machine culture must not change the digits or separators.
        var before = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("ar-EG");
            CampaignSummary.Money(piastres).ShouldBe(expected);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }
}
