using CsCheck;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using static Zebda.Domain.Tests.Gamification.EvaluationTestData;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>P5 B2a: who counts, the tier, the friends' credit and the fraud signals (08 §4, §5).</summary>
public class GroupEvaluatorTests
{
    // Worked examples of the Task Spec.
    [Fact]
    public void Example1_TheGroupOf08()
    {
        GroupEvaluationInput With(long c) => Group(Friend(B, 15_000), Friend(C, c), Friend(D, 12_000) with { DeviceHash = OrganiserPhone });

        var first = With(8_000).Evaluate();
        first.Members().ShouldBe(["B counts", "C ParticipationNotMet, missing 2000", "D DeviceSharedWithOrganiser"]);
        first.Outcome().ShouldBe("1 counts, tier 500, next 2");
        first.SignalTexts().ShouldBe(["DeviceSharedWithOrganiser D"]);
        first.ShouldFlag.ShouldBeFalse();
        first.Members.Select(m => m.ItemsSubtotal).ShouldBe([15_000, 8_000, 12_000]);
        first.Members.Select(m => m.Qualifies).ShouldBe([true, false, false]);

        var second = With(10_000).Evaluate();
        second.Members().ShouldBe(["B counts", "C counts", "D DeviceSharedWithOrganiser"]);
        second.Outcome().ShouldBe("2 counts, tier 800, next 4");
    }

    [Fact]
    public void Example2_OnlyTheFirstWhoOtherwiseCounts_TakesTheSharedPhone()
    {
        GroupEvaluationInput With(long b) =>
            Group(Friend(B, b) with { DeviceHash = SharedPhone }, Friend(C, 12_000) with { DeviceHash = SharedPhone }, Friend(D, 15_000) with { DeviceHash = SharedPhone });

        var first = With(8_000).Evaluate();
        first.Members().ShouldBe(["B ParticipationNotMet, missing 2000", "C counts", "D DeviceSharedWithMember"]);
        first.QualifyingMembers.ShouldBe(1);
        first.SignalTexts().ShouldBe(["DeviceSharedWithMember D"]);
        first.ShouldFlag.ShouldBeFalse();

        var second = With(10_000).Evaluate();
        second.Members().ShouldBe(["B counts", "C DeviceSharedWithMember", "D DeviceSharedWithMember"]);
        second.QualifyingMembers.ShouldBe(1);
        second.SignalTexts().ShouldBe(["DeviceSharedWithMember C", "DeviceSharedWithMember D"]);
        second.ShouldFlag.ShouldBeTrue();
    }

    [Fact]
    public void Example3_FriendsCredit_IsLostWithTheOrganisersLimit()
    {
        var input = Group(Friend(B, 12_340), Friend(C, 12_339)).FriendsGet(RewardValueType.Percent, 1250).WithRules(r => r.Group(g => g with { MinQualifyingMembersToCheckout = 2 }));

        var below = input.WithOrganiser(o => o with { RewardedGroupsInPeriod = 2 }).Evaluate();
        below.Credits().ShouldBe([1_543, 1_542]);
        below.Tier!.Value.ShouldBe(800);
        below.NoReward.ShouldBeNull();

        var at = input.WithOrganiser(o => o with { RewardedGroupsInPeriod = 3 }).Evaluate();
        at.NoReward.ShouldBe(NoRewardReason.OrganiserLimitReached);
        at.Members().ShouldBe(["B counts", "C counts"]);
        at.HasEnoughMembers.ShouldBeTrue();
        at.Outcome().ShouldBe("2 counts, tier none, next none");
        at.Credits().ShouldBe([0, 0]);
    }

    [Fact]
    public void Example4_ManyWebJoins_FlagTheGroup_ButTheMembersCount()
    {
        var six = (Group(Friend(B)) with { WebJoinsFromOneIp = 6 }).Evaluate();
        six.Members().ShouldBe(["B counts"]);
        six.Tier!.Value.ShouldBe(500);
        six.SignalTexts().ShouldBe(["ManyWebJoinsFromOneIp group"]);
        six.ShouldFlag.ShouldBeTrue();

        var five = (Group(Friend(B)) with { WebJoinsFromOneIp = 5 }).Evaluate();
        five.Signals.ShouldBeEmpty();
        five.ShouldFlag.ShouldBeFalse();
    }

    [Fact]
    public void Example5_OneMemberCanGiveTwoSignals()
    {
        var result = Group(Friend(D, 12_000) with { DeviceHash = OrganiserPhone, AccountsOnDevice = 4 }).Evaluate();

        result.Members().ShouldBe(["D DeviceSharedWithOrganiser"]);
        result.SignalTexts().ShouldBe(["DeviceSharedWithOrganiser D", "TooManyAccountsOnDevice D"]);
        result.ShouldFlag.ShouldBeTrue();
        result.Outcome().ShouldBe("0 counts, tier none, next 1");
    }

    /// <summary>Q16, default «yes»: the campaign promises the friend's reward to every counted friend.</summary>
    [Fact]
    public void Example6_ACountedFriendIsPaid_AlsoBelowTheFirstTier()
    {
        var result = Group(Friend(B), Friend(C, 1)).FriendsGet(RewardValueType.Fixed, 2_000)
            .WithRules(r => r.Reward(o => o with { Tiers = [CampaignTestData.Tier(2, 800)] })).Evaluate();

        result.Outcome().ShouldBe("1 counts, tier none, next 2");
        result.NoReward.ShouldBeNull();
        result.Credits().ShouldBe([2_000, 0]);
    }

    // Each check alone, in pairs and at its limit.
    private static readonly (DisqualificationReason Reason, Func<MemberFacts, MemberFacts> Fail)[] Checks =
    [
        (DisqualificationReason.AccountInactive, m => m with { IsAccountInactive = true }),
        (DisqualificationReason.HasDeliveredOrder, m => m with { HasDeliveredOrder = true }),
        (DisqualificationReason.CountedBefore, m => m with { CountedBefore = true }),
        (DisqualificationReason.PairLimitReached, m => m with { TimesRewardedWithOrganiser = 2 }),
        (DisqualificationReason.DeviceSharedWithOrganiser, m => m with { DeviceHash = OrganiserPhone }),
        (DisqualificationReason.TooManyAccountsOnDevice, m => m with { AccountsOnDevice = 4 }),
        (DisqualificationReason.ParticipationNotMet, m => m with { Lines = [Line(9_999)] }),
    ];

    public static TheoryData<int> CheckNumbers => [.. Enumerable.Range(0, Checks.Length)];

    private static GroupEvaluationInput NewCustomersOnly(params IReadOnlyList<MemberFacts> members) =>
        Group(members).WithRules(r => r.Eligibility(e => e with { Invitees = InviteeEligibility.NewCustomersOnly }));

    [Theory]
    [MemberData(nameof(CheckNumbers))]
    public void EachCheck_GivesItsReason_AndTheEarlierOneWins(int check)
    {
        var (reason, fail) = Checks[check];
        ReasonOf(fail(Friend(B))).ShouldBe(reason);
        if (check + 1 < Checks.Length)
        {
            ReasonOf(Checks[check + 1].Fail(fail(Friend(B)))).ShouldBe(reason);
        }

        static DisqualificationReason? ReasonOf(MemberFacts member) => NewCustomersOnly(member).Evaluate().Members.Single().Reason;
    }

    /// <summary>Nobody is told to add products when that would not help.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Missing_IsOnlyGivenForParticipation(int check)
    {
        var (reason, fail) = Checks[check];
        NewCustomersOnly(Friend(B, 8_000)).Evaluate().Members.Single().Missing.ShouldBe(2_000);

        var member = NewCustomersOnly(fail(Friend(B, 8_000))).Evaluate().Members.Single();

        (member.Reason, member.Missing).ShouldBe((reason, 0));
    }

    /// <summary>Only a member who counts takes the place of the phone (D-069).</summary>
    [Theory]
    [MemberData(nameof(CheckNumbers))]
    public void AMemberWhoDoesNotCount_LeavesTheSharedPhoneToTheNext(int check)
    {
        var (reason, fail) = Checks[check];
        var first = fail(Friend(B) with { DeviceHash = SharedPhone });
        var result = NewCustomersOnly(first, Friend(C) with { DeviceHash = SharedPhone }).Evaluate();

        result.Members.Select(m => m.Reason).ShouldBe([reason, null]);
    }

    /// <summary>The last check looks only at members who pass all others, so its reason and its signal never replace an earlier one.</summary>
    [Theory]
    [MemberData(nameof(CheckNumbers))]
    public void TheSharedPhone_IsTheLastReason(int check)
    {
        var (reason, fail) = Checks[check];
        var second = fail(Friend(C) with { DeviceHash = SharedPhone });
        var result = NewCustomersOnly(Friend(B) with { DeviceHash = SharedPhone }, second).Evaluate();

        result.Members.Select(m => m.Reason).ShouldBe([null, reason]);
        result.Signals.ShouldNotContain(s => s.Type == FraudSignalType.DeviceSharedWithMember);
    }

    [Fact]
    public void AnyCustomer_IgnoresEarlierOrdersAndGroups() =>
        Group(Friend(B) with { HasDeliveredOrder = true, CountedBefore = true }).Evaluate().Members().ShouldBe(["B counts"]);

    [Theory]
    [InlineData(1, "B counts")]
    [InlineData(2, "B PairLimitReached")]
    [InlineData(3, "B PairLimitReached")]
    public void PairLimit(int times, string expected) => Group(Friend(B) with { TimesRewardedWithOrganiser = times }).Evaluate().Members().ShouldBe([expected]);

    [Theory]
    [InlineData(2, "B counts", 0)]
    [InlineData(3, "B counts", 0)]
    [InlineData(4, "B TooManyAccountsOnDevice", 1)]
    public void AccountsOnOneDevice(int accounts, string expected, int signals)
    {
        var result = Group(Friend(B) with { AccountsOnDevice = accounts }).Evaluate();
        result.Members().ShouldBe([expected]);
        result.Signals.Count.ShouldBe(signals);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void WebJoinsFromOneIp(int joins, bool flag) => (Group(Friend(B)) with { WebJoinsFromOneIp = joins }).Evaluate().ShouldFlag.ShouldBe(flag);

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void SignalsToFlag(int signals, bool flag)
    {
        var result = Group([.. Enumerable.Range(1, signals).Select(i => Friend(Id(i)) with { AccountsOnDevice = 4 })]).Evaluate();
        result.Signals.Count.ShouldBe(signals);
        result.ShouldFlag.ShouldBe(flag);
    }

    /// <summary>A member with an inactive account and a suspicious phone is still worth a look.</summary>
    [Fact]
    public void Signals_AreGivenForMembersWhoAlreadyFailed_InTheOrderOfMembersAndChecks()
    {
        var input = Group(
            Friend(B) with { IsAccountInactive = true, DeviceHash = OrganiserPhone, AccountsOnDevice = 4 },
            Friend(C) with { DeviceHash = SharedPhone },
            Friend(D) with { DeviceHash = SharedPhone });

        var result = (input with { WebJoinsFromOneIp = 6 }).Evaluate();

        result.Members().ShouldBe(["B AccountInactive", "C counts", "D DeviceSharedWithMember"]);
        result.SignalTexts().ShouldBe(["DeviceSharedWithOrganiser B", "TooManyAccountsOnDevice B", "DeviceSharedWithMember D", "ManyWebJoinsFromOneIp group"]);
    }

    [Fact]
    public void AnUnknownDevice_NeverFailsACheck()
    {
        var result = Group(Friend(B) with { DeviceHash = null, AccountsOnDevice = 9 }, Friend(C) with { DeviceHash = null, AccountsOnDevice = 0 })
            .WithOrganiser(o => o with { DeviceHash = null }).Evaluate();

        result.Members().ShouldBe(["B counts", "C counts"]);
        result.Signals.ShouldBeEmpty();
    }

    // Participation.
    [Theory]
    [InlineData(9_999, "B ParticipationNotMet, missing 1")]
    [InlineData(10_000, "B counts")]
    [InlineData(10_001, "B counts")]
    public void MinMemberSubtotal_SumsTheLines(long subtotal, string expected) =>
        Group(Friend(B) with { Lines = [Line(4_000), Line(subtotal - 4_000, variant: OtherVariant)] }).Evaluate().Members().ShouldBe([expected]);

    private static GroupEvaluationInput EligibleProducts(params MemberLine[] lines) =>
        Group(Friend(B) with { Lines = lines }).WithRules(r => r.Participation(p => p with
        {
            Rule = ParticipationRule.EligibleProducts,
            EligibleProductIds = [Product],
            EligibleCategoryIds = [ParentCategory],
            MinEligibleQuantity = 3,
        }));

    [Theory]
    [InlineData(2, "B ParticipationNotMet, missing 1")]
    [InlineData(3, "B counts")]
    [InlineData(4, "B counts")]
    public void EligibleProducts_CountsPieces(int quantity, string expected) =>
        EligibleProducts(Line(100, quantity - 1), Line(100, 1, OtherVariant)).Evaluate().Members().ShouldBe([expected]);

    [Fact]
    public void EligibleProducts_ByProductOrAnyCategoryAbove()
    {
        var other = Id(0x21);
        long MissingWith(MemberLine line) => EligibleProducts(line).Evaluate().Members.Single().Missing;

        MissingWith(Line(100, 2)).ShouldBe(1);
        MissingWith(Line(100, 2, product: other, categories: [ParentCategory])).ShouldBe(1);
        MissingWith(Line(100, 2, product: other, categories: [Category, ParentCategory])).ShouldBe(1);
        MissingWith(Line(100, 2, categories: [Category, ParentCategory])).ShouldBe(1); // both, counted once
        MissingWith(Line(100, 2, product: other, categories: [Category])).ShouldBe(3);
        MissingWith(Line(100, 2, product: other)).ShouldBe(3);
    }

    private static GroupEvaluationInput CopyCart(IReadOnlyList<TemplateLine> template, params MemberLine[] lines) =>
        Group(Friend(B) with { Lines = lines }).WithRules(r => r.Participation(p => p with { Rule = ParticipationRule.CopyOrganiserCart })) with { Template = template };

    [Theory]
    [InlineData(1, "B ParticipationNotMet, missing 1")]
    [InlineData(2, "B counts")]
    [InlineData(3, "B counts")]
    public void CopyOrganiserCart_NeedsTheTemplateQuantity(int quantity, string expected) =>
        CopyCart([new(Variant, 2, true)], Line(100, quantity)).Evaluate().Members().ShouldBe([expected]);

    [Fact]
    public void CopyOrganiserCart_LooksAtAvailableLinesOnly()
    {
        TemplateLine first = new(Variant, 2, true), second = new(OtherVariant, 1, true);

        CopyCart([first, second], Line(100, 2), Line(100, 1, OtherVariant)).Evaluate().Members().ShouldBe(["B counts"]);
        CopyCart([first, second], Line(100, 2)).Evaluate().Members().ShouldBe(["B ParticipationNotMet, missing 1"]);
        CopyCart([first, second]).Evaluate().Members().ShouldBe(["B ParticipationNotMet, missing 2"]);
        CopyCart([first, second with { IsAvailable = false }], Line(100, 2)).Evaluate().Members().ShouldBe(["B counts"]);
        CopyCart([first with { IsAvailable = false }, second with { IsAvailable = false }], Line(100, 2)).Evaluate().Members().ShouldBe(["B TemplateUnavailable"]);
        CopyCart([]).Evaluate().Members().ShouldBe(["B TemplateUnavailable"]);
    }

    /// <summary>The pairs around check 7, whose second reason does not fit in the table above.</summary>
    [Fact]
    public void TemplateUnavailable_ComesAfterTheChecksOfTheAccountAndThePhone()
    {
        var input = CopyCart([]);

        (input with { Members = [Friend(B) with { AccountsOnDevice = 4 }] }).Evaluate().Members().ShouldBe(["B TooManyAccountsOnDevice"]);
        (input with { Members = [Friend(B) with { DeviceHash = SharedPhone }, Friend(C) with { DeviceHash = SharedPhone }] }).Evaluate().Members()
            .ShouldBe(["B TemplateUnavailable", "C TemplateUnavailable"]);
    }

    [Fact]
    public void ALineWithAnIssue_CountsForNothing()
    {
        var issue = Line(20_000, 9, hasIssue: true);

        var subtotal = Group(Friend(B) with { Lines = [issue, Line(400)] }).Evaluate().Members.Single();
        (subtotal.Missing, subtotal.ItemsSubtotal).ShouldBe((9_600, 400));
        EligibleProducts(issue).Evaluate().Members().ShouldBe(["B ParticipationNotMet, missing 3"]);
        CopyCart([new(Variant, 2, true)], issue).Evaluate().Members().ShouldBe(["B ParticipationNotMet, missing 1"]);

        var paid = Group(Friend(B) with { Lines = [issue, Line(10_000)] }).FriendsGet(RewardValueType.Percent, 1000).Evaluate();
        paid.Credits().ShouldBe([1_000]);
    }

    // Group.
    [Theory]
    [InlineData(0, "0 counts, tier none, next 1")]
    [InlineData(1, "1 counts, tier 500, next 2")]
    [InlineData(2, "2 counts, tier 800, next 4")]
    [InlineData(3, "3 counts, tier 800, next 4")]
    [InlineData(4, "4 counts, tier 1200, next none")]
    [InlineData(5, "5 counts, tier 1200, next none")]
    [InlineData(6, "5 counts, tier 1200, next none")] // at most maxMembers
    public void Tiers(int friends, string expected) => Group(Friends(friends)).Evaluate().Outcome().ShouldBe(expected);

    [Theory]
    [InlineData(1, false, "1 counts, tier none, next 2")]
    [InlineData(2, true, "2 counts, tier 800, next none")]
    [InlineData(3, true, "3 counts, tier 800, next none")]
    public void FirstTierAndMinimumToCheckOut(int friends, bool enough, string expected)
    {
        var result = Group(Friends(friends))
            .WithRules(r => r.Reward(o => o with { Tiers = [CampaignTestData.Tier(2, 800)] }).Group(g => g with { MinQualifyingMembersToCheckout = 2 })).Evaluate();

        result.HasEnoughMembers.ShouldBe(enough);
        result.Outcome().ShouldBe(expected);
    }

    [Theory]
    [InlineData(false, 2, null)]
    [InlineData(false, 3, NoRewardReason.OrganiserLimitReached)]
    [InlineData(false, 4, NoRewardReason.OrganiserLimitReached)]
    [InlineData(true, 2, NoRewardReason.OrganiserInactive)]
    [InlineData(true, 3, NoRewardReason.OrganiserLimitReached)] // the limit stays after unblocking
    public void NoReward_LeavesTheMembersAsTheyAre(bool inactive, int groups, NoRewardReason? expected)
    {
        var input = Group(Friend(B), Friend(C, 8_000), Friend(D) with { AccountsOnDevice = 4 }).FriendsGet(RewardValueType.Fixed, 2_000);
        var result = input.WithOrganiser(o => o with { IsAccountInactive = inactive, RewardedGroupsInPeriod = groups }).Evaluate();

        result.NoReward.ShouldBe(expected);
        result.Members().ShouldBe(input.Evaluate().Members());
        result.SignalTexts().ShouldBe(["TooManyAccountsOnDevice D"]);
        result.HasEnoughMembers.ShouldBeTrue();
        result.Outcome().ShouldBe(expected is null ? "1 counts, tier 500, next 2" : "1 counts, tier none, next none");
        result.Credits().ShouldBe(expected is null ? [2_000, 0, 0] : [0, 0, 0]);
    }

    [Fact]
    public void FriendsWithoutAReward_GetNothing()
    {
        Group(Friend(B)).Evaluate().Credits().ShouldBe([0]); // disabled in the example
        Group(Friend(B)).WithRules(r => r with { InviteeReward = null }).Evaluate().Credits().ShouldBe([0]);
    }

    [Theory]
    [InlineData(RewardValueType.Fixed, 20_000)]
    [InlineData(RewardValueType.Percent, 1_250)]
    public void TheOrganisersMaximum_DoesNotLimitAFriendsCredit(RewardValueType type, long value)
    {
        var input = Group(Friend(B, 160_000)).FriendsGet(type, value);

        input.Rules.OrganiserReward.MaxAmount.ShouldBe(15_000);
        input.Evaluate().Credits().ShouldBe([20_000]);
    }

    [Fact]
    public void Members_AreOrderedByJoinTime_ThenById()
    {
        var sameTime = Friend(C).JoinedAt;
        var result = Group(
            Friend(D) with { JoinedAt = sameTime, DeviceHash = SharedPhone },
            Friend(C) with { DeviceHash = SharedPhone },
            Friend(B) with { JoinedAt = sameTime.AddTicks(10) }).Evaluate();

        result.Members().ShouldBe(["C counts", "D DeviceSharedWithMember", "B counts"]);
    }

    // Properties.
    private const long Iterations = 5_000;

    /// <summary>Few phones, products and amounts around the limits, so that every reason and several signals occur.</summary>
    private static readonly Gen<GroupEvaluationInput> InputGen =
        from rule in Gen.Enum<ParticipationRule>()
        from invitees in Gen.Enum<InviteeEligibility>()
        from friendsReward in Gen.Enum<RewardValueType>()
        from members in MemberGen.Array[0, 7]
        from template in Gen.Select(Gen.Int[1, 3], Gen.Bool, (quantity, available) => (quantity, available)).Array[0, 3]
        from groups in Gen.Int[0, 3]
        from joins in Gen.Int[3, 7]
        select (Group([.. members.Select((m, i) => m with { MemberId = Id(i + 1) })]).FriendsGet(friendsReward, 1250)
            .WithRules(r => r
                .Participation(p => p with { Rule = rule, EligibleProductIds = [Id(0x20)], EligibleCategoryIds = [Id(0x31)], MinEligibleQuantity = 3 })
                .Eligibility(e => e with { Invitees = invitees }))
            .WithOrganiser(o => o with { RewardedGroupsInPeriod = groups })) with
        {
            Template = [.. template.Select((t, i) => new TemplateLine(Id(0x10 + i), t.quantity, t.available))],
            WebJoinsFromOneIp = joins,
        };

    private static readonly string?[] Phones = [null, OrganiserPhone, SharedPhone, "phone-1", "phone-2"];

    private static Gen<MemberFacts> MemberGen =>
        from minute in Gen.Int[0, 3]
        from problem in Gen.Int[0, 9]
        from phone in Gen.Int[0, Phones.Length - 1].Select(i => Phones[i])
        from accounts in Gen.Int[2, 4]
        from lines in LineGen.Array[0, 4]
        select new MemberFacts(
            Guid.Empty, CampaignTestData.Now.AddMinutes(minute), problem == 1, problem == 2, problem == 3, problem == 4 ? 2 : 0, phone, accounts, lines);

    private static Gen<MemberLine> LineGen =>
        from variant in Gen.Int[0x10, 0x12]
        from product in Gen.Int[0x20, 0x22]
        from category in Gen.Int[0x30, 0x32]
        from quantity in Gen.Int[1, 3]
        from subtotal in Gen.Long[1, 9_000]
        from issue in Gen.Int[0, 4]
        select new MemberLine(Id(variant), Id(product), [Id(category)], quantity, subtotal, issue == 0);

    /// <summary>Everything in the result, because records compare lists by reference.</summary>
    private static string Everything(GroupEvaluation result) => string.Join(
        '\n',
        [result.ToString(), .. result.Members.Select(m => m.ToString()), .. result.Signals.Select(s => s.ToString())]);

    [Fact]
    public void Order_DoesNotMatter() => Gen.Select(InputGen, Gen.Int).Sample((input, seed) =>
    {
        var random = new Random(seed);
        var shuffled = input with
        {
            Members = Shuffle(input.Members.Select(m => m with { Lines = Shuffle(m.Lines) })),
            Template = Shuffle(input.Template),
        };
        return Everything(shuffled.Evaluate()) == Everything(input.Evaluate());

        T[] Shuffle<T>(IEnumerable<T> items)
        {
            var array = items.ToArray();
            random.Shuffle(array);
            return array;
        }
    }, iter: Iterations);

    [Fact]
    public void AddingALineWithAnIssue_ChangesNothing() => Gen.Select(InputGen, LineGen).Sample(
        (input, line) =>
        {
            var more = input with { Members = [.. input.Members.Select(m => m with { Lines = [.. m.Lines, line with { HasIssue = true }] })] };
            return Everything(more.Evaluate()) == Everything(input.Evaluate());
        },
        iter: Iterations);

    /// <summary>The same group with and without a flag: only the flag and the signal about the whole group differ.</summary>
    [Fact]
    public void AFlag_ChangesNoAmount() => InputGen.Sample(
        input =>
        {
            var flagged = (input with { WebJoinsFromOneIp = 6 }).Evaluate();
            var calm = (input with { WebJoinsFromOneIp = 0, Limits = input.Limits with { SignalsToFlag = int.MaxValue } }).Evaluate();
            return flagged.ShouldFlag && !calm.ShouldFlag
                && flagged.Members.SequenceEqual(calm.Members)
                && Everything(flagged with { ShouldFlag = false, Signals = calm.Signals }) == Everything(calm);
        },
        iter: Iterations);

    /// <summary>The other properties say nothing about a case that the generator never makes.</summary>
    [Fact]
    public void TheGenerator_ReachesEveryReason()
    {
        var seen = new HashSet<DisqualificationReason?>();
        InputGen.Sample(input => seen.UnionWith(input.Evaluate().Members.Select(m => m.Reason)), iter: Iterations, threads: 1);
        seen.ShouldBe([null, .. Enum.GetValues<DisqualificationReason>()], ignoreOrder: true);
    }
}
