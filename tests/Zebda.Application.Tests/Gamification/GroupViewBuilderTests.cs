using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Common.Paging;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Groups;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Tests.Cart;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Tests.Gamification;

/// <summary>P5 B3c: who sees what of a group. The decision and the price are given, so every case is written down here; the real ones run on PostgreSQL.</summary>
public sealed class GroupViewBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid GroupId = Guid.CreateVersion7();
    private static readonly Guid CampaignId = Guid.CreateVersion7();
    private static readonly Guid Unknown = Guid.CreateVersion7();
    private static readonly Guid SoldOut = Guid.CreateVersion7();

    private readonly GroupPerson _organiser = Person(GroupMemberRole.Organiser, JoinChannel.App, 0, (Guid.CreateVersion7(), 3), (Guid.CreateVersion7(), 1));
    private readonly GroupPerson _sara = Person(GroupMemberRole.Member, JoinChannel.Web, 1, (Guid.CreateVersion7(), 2), (SoldOut, 5));
    private readonly GroupPerson _omar = Person(GroupMemberRole.Member, JoinChannel.App, 2);
    private readonly Dictionary<Guid, string> _names;
    private readonly IGroupDataReader _data = Substitute.For<IGroupDataReader>();
    private readonly IGroupViewReader _groups = Substitute.For<IGroupViewReader>();
    private readonly IOrderStatusReader _orders = Substitute.For<IOrderStatusReader>();
    private readonly ICartQuoteCalculator _calculator = Substitute.For<ICartQuoteCalculator>();
    private readonly ICustomerDirectory _customers = Substitute.For<ICustomerDirectory>();
    private readonly GroupOrderOptions _options = new() { InviteBaseUrl = "https://zebda.test" };

    private CampaignRules _rules = GroupTestWorld.Rules();
    private GroupHead _head = new(GroupOrderStatus.Open, Now.AddMinutes(90), "K7M3QX9P", "اطلب مع صحابك", null);
    private DisqualificationReason? _reasonOfSara;
    private NoRewardReason? _noReward;
    private RewardTier? _tier = new() { QualifyingMembers = 1, Value = 500 };
    private RewardTier? _next = new() { QualifyingMembers = 2, Value = 800 };
    private long _reward = 350;
    private long _otherDiscounts = 100;

    public GroupViewBuilderTests()
    {
        _names = new() { [_organiser.CustomerId] = "أحمد", [_sara.CustomerId] = "سارة", [_omar.CustomerId] = "عمر" };
        _data.LoadAsync(GroupId, Now, Arg.Any<CancellationToken>()).Returns(_ => new GroupData(
            GroupId, CampaignId, _rules, [], [_organiser, _sara, _omar], new GroupHistory(0, new HashSet<Guid>(), new Dictionary<Guid, int>(), 0)));
        _groups.GetHeadAsync(GroupId, Arg.Any<CancellationToken>()).Returns(_ => _head);
        _customers.GetSummariesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<IReadOnlyCollection<Guid>>()
            .Where(_names.ContainsKey).ToDictionary(id => id, id => new CustomerSummary(id, _names[id], CustomerAccountStatus.Active)));
        _calculator.PriceAsync(Arg.Any<CartQuoteInput>(), Arg.Any<CancellationToken>()).Returns(c => Price(c.Arg<CartQuoteInput>()));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GroupPerson Person(GroupMemberRole role, JoinChannel via, int minute, params (Guid Variant, int Quantity)[] items) => new(
        Guid.CreateVersion7(), Guid.CreateVersion7(), role, via, Now.AddMinutes(minute - 30), $"hash-{minute}",
        [.. items.Select(i => new GroupItem(i.Variant, i.Quantity, Now))]);

    /// <summary>Every piece costs 1,000, and the organiser has credit that nobody may see.</summary>
    private PricedQuote Price(CartQuoteInput input)
    {
        var lines = input.Lines.Select(l => new QuoteLine(
            l.VariantId, l.ProductId, l.ProductName, l.VariantName, l.ImageUrl, l.Quantity, l.UnitPrice, l.UnitSalePrice, l.UnitPrice * l.Quantity, l.Availability, l.MaxPerOrder, l.Issue)).ToList();
        var subtotal = lines.Where(l => l.Issue is null).Sum(l => l.LineSubtotal);
        List<QuoteDiscount> discounts = [new(DiscountSource.Promotion, null, "عرض", _otherDiscounts)];
        if (input.GroupReward is not null)
        {
            discounts.Add(new(DiscountSource.GroupReward, CampaignId, "مكافأة", _reward));
        }

        var total = discounts.Sum(d => d.Amount);
        return new(new Quote(lines, subtotal, discounts, total, 0, 987_654, 2_500, 50_000, 0, subtotal - total, 0, true, true, null), new Dictionary<int, long>(), null, 0);
    }

    private GroupViewBuilder Builder()
    {
        var time = new FakeTimeProvider(Now);
        var campaignType = Substitute.For<ICampaignType>();
        campaignType.Evaluate(Arg.Any<GroupEvaluationInput>()).Returns(_ => new GroupEvaluation(
            [new(_sara.MemberId, _reasonOfSara, _reasonOfSara == DisqualificationReason.ParticipationNotMet ? 2_000 : 0, 2_000, 0), new(_omar.MemberId, DisqualificationReason.PairLimitReached, 0, 0, 0)],
            _reasonOfSara is null ? 1 : 0, true, _noReward, _noReward is null ? _tier : null, _noReward is null ? _next : null, [], false));
        var lines = Substitute.For<IOrderLineEvaluator>();
        lines.EvaluateAsync(Arg.Any<IReadOnlyList<OrderLineItem>>(), Arg.Any<CancellationToken>()).Returns(c => Lines(c.Arg<IReadOnlyList<OrderLineItem>>()));
        var orders = Substitute.For<ICustomerOrderHistory>();
        orders.GetCustomersWithDeliveredOrderAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid>());
        var devices = Substitute.For<IDeviceSignals>();
        devices.GetCustomersAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<string, IReadOnlySet<Guid>>());
        var pricer = new GroupPricer(
            campaignType, lines, _calculator, _customers, orders, devices, Substitute.For<ICatalogVariantReader>(), Options.Create(new FraudOptions()), time);
        return new(_data, _groups, pricer, _customers, _orders, Options.Create(_options), time);
    }

    /// <summary>As the real one: a variant the catalogue does not know is left out, so <c>Position</c> and <c>Source</c> differ after it.</summary>
    private static List<EvaluatedOrderLine> Lines(IReadOnlyList<OrderLineItem> items)
    {
        var lines = new List<EvaluatedOrderLine>();
        foreach (var (item, source) in items.Select((i, n) => (i, n)).Where(i => i.i.VariantId != Unknown))
        {
            var product = CartHandlerTests.Snapshot(item.VariantId);
            var soldOut = item.VariantId == SoldOut;
            lines.Add(new(
                source,
                new QuoteLineInput(
                    item.VariantId, product.ProductId, "منتج", "عبوة", null, product.CategoryPath, 1_000, null, item.Quantity, lines.Count, null,
                    soldOut ? LineAvailability.OutOfStock : LineAvailability.Available, soldOut ? new QuoteLineIssue("cart.item_out_of_stock", "نفد") : null),
                product));
        }

        return lines;
    }

    private async Task<GroupOrderResponse> ViewAsync(GroupPerson viewer) => (await Builder().BuildAsync(GroupId, viewer.CustomerId, Ct)).Value;

    [Fact]
    public async Task TheOrganiser_SeesEverybodysRow()
    {
        _reasonOfSara = DisqualificationReason.ParticipationNotMet;
        _tier = null;

        var view = await ViewAsync(_organiser);

        (view.Id, view.Status, view.InviteCode, view.InviteUrl).ShouldBe((GroupId, GroupOrderStatus.Open, "K7M3QX9P", "https://zebda.test/g/K7M3QX9P"));
        (view.ExpiresAt, view.ExpiresAt.Kind, view.SecondsRemaining).ShouldBe((Now.AddMinutes(90).UtcDateTime, DateTimeKind.Utc, 5_400));
        (view.ViewerRole, view.ViewerMemberId, view.CanManage, view.MemberCount, view.MaxMembers).ShouldBe((GroupMemberRole.Organiser, _organiser.MemberId, true, 2, 5));
        view.Organiser.FirstName.ShouldBe("أحمد");
        view.Members.Select(m => (m.MemberId, m.FirstName, m.Role, m.ItemCount, m.JoinedVia, m.Subtotal)).ShouldBe(
        [
            (_organiser.MemberId, "أحمد", GroupMemberRole.Organiser, 2, JoinChannel.App, 4_000),
            (_sara.MemberId, "سارة", GroupMemberRole.Member, 2, JoinChannel.Web, 2_000),
            (_omar.MemberId, "عمر", GroupMemberRole.Member, 0, JoinChannel.App, 0),
        ]);
        view.Members.Select(m => m.Qualification).ShouldBe(
        [
            null,
            new(GroupQualification.NotYet, "أضف منتجات بقيمة 20 جنيه أخرى"),
            new(GroupQualification.NotEligible, "غير مؤهل لهذا العرض"),
        ]);
        view.Members.Select(m => m.Items!.Select(i => (i.VariantId, i.Quantity)).ToArray()).ShouldBe(
            [.. new[] { _organiser, _sara, _omar }.Select(p => p.Items.Select(i => (i.VariantId, i.Quantity)).ToArray())]);
        view.Members[1].Items![1].Issue!.Message.ShouldBe(GroupIssueTexts.OutOfStock);
        view.Reward.ShouldBe(new GroupReward(0, null, new GroupNextTier(2, "خصم 8%", 2)));
        view.Totals.ShouldBe(new GroupTotals(6_000, 5_900));
        (view.OrganiserLimitReached, view.NoRewardText, view.OrderId, view.OrderStatus).ShouldBe((false, null, null, null));
    }

    /// <summary>08 §8. By JSON, so a new member of the response is noticed here too.</summary>
    [Fact]
    public async Task AMember_SeesOnlyTheOwnRow()
    {
        var json = JsonSerializer.SerializeToElement(await ViewAsync(_sara));

        json.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Null).Select(p => p.Name).ShouldBe(
            ["Reward", "Totals", "OrganiserLimitReached", "NoRewardText", "OrderId", "OrderStatus"]);
        json.GetProperty("ViewerMemberId").GetGuid().ShouldBe(_sara.MemberId);
        json.GetProperty("CanManage").GetBoolean().ShouldBeFalse();
        var rows = json.GetProperty("Members").EnumerateArray().ToList();
        rows.Select(r => string.Join(' ', r.EnumerateObject().Where(p => p.Value.ValueKind != JsonValueKind.Null).Select(p => p.Name))).ShouldBe(
        [
            "MemberId FirstName Role ItemCount",
            "MemberId FirstName Role ItemCount JoinedVia Subtotal Qualification Items",
            "MemberId FirstName Role ItemCount",
        ]);
        rows.Select(r => r.GetProperty("ItemCount").GetInt32()).ShouldBe([2, 2, 0]);
        rows[1].GetProperty("Qualification").GetProperty("ReasonText").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    /// <summary>The answer has no field for them; <c>GroupData</c>, <c>GroupPricing</c> and the quote do.</summary>
    [Fact]
    public async Task NobodyGetsCustomerIdsDevicesOrTheCredit()
    {
        foreach (var viewer in new[] { _organiser, _sara, _omar })
        {
            var json = JsonSerializer.Serialize(await ViewAsync(viewer));

            json.ShouldNotContain("hash-");
            json.ShouldNotContain("987654");
            json.ShouldNotContain(nameof(DisqualificationReason.PairLimitReached));
            new[] { _organiser, _sara, _omar }.ShouldAllBe(p => !json.Contains(p.CustomerId.ToString()));
        }
    }

    [Fact]
    public async Task Texts_ComeFromTheRulesOfTheGroup_AndTheTitleFromTheCampaign()
    {
        _rules = _rules with { InviteeReward = new() { Enabled = false, ValueType = RewardValueType.Fixed, Value = 2_000, CreditExpiryDays = 30 } };
        var off = (await ViewAsync(_sara)).Campaign;
        _rules = _rules with { InviteeReward = _rules.InviteeReward with { Enabled = true } };

        off.ShouldBe(new GroupCampaign(
            CampaignId, "اطلب مع صحابك", "كل صديق يضيف منتجات بقيمة 100 جنيه على الأقل يُحسب في المكافأة.",
            "يحصل صاحب الطلب على خصم فوري من قيمة الطلب الجماعي بعد الخصومات الأخرى: 5% مع صديق واحد أو أكثر.", null));
        (await ViewAsync(_sara)).Campaign.InviteeRewardText.ShouldBe("كل صديق محسوب يحصل بعد توصيل الطلب على رصيد مكافآت 20 جنيه، صالح لمدة 30 يوم.");
    }

    [Theory]
    [InlineData(OrganiserRewardKind.Instant, RewardValueType.Percent, "خصم 5%", "خصم 8%", RewardKind.InstantPercent)]
    [InlineData(OrganiserRewardKind.Instant, RewardValueType.Fixed, "خصم 5 جنيه", "خصم 8 جنيه", RewardKind.InstantFixed)]
    [InlineData(OrganiserRewardKind.Credit, RewardValueType.Percent, "رصيد مكافآت 5%", "رصيد مكافآت 8%", RewardKind.Credit)]
    [InlineData(OrganiserRewardKind.Credit, RewardValueType.Fixed, "رصيد مكافآت 5 جنيه", "رصيد مكافآت 8 جنيه", RewardKind.Credit)]
    public async Task Tiers_SayWhatIsReachedAndWhatIsNext(OrganiserRewardKind kind, RewardValueType type, string current, string next, RewardKind expected)
    {
        _rules = _rules with { OrganiserReward = _rules.OrganiserReward with { Kind = kind, ValueType = type } };

        var reward = (await ViewAsync(_organiser)).Reward.ShouldNotBeNull();

        reward.QualifyingMembers.ShouldBe(1);
        (reward.CurrentTier!.QualifyingMembers, reward.CurrentTier.Text, reward.CurrentTier.Kind, reward.CurrentTier.NoteText).ShouldBe((1, current, expected, null));
        reward.CurrentTier.EstimatedAmount.ShouldBeGreaterThan(0);
        reward.NextTier.ShouldBe(new GroupNextTier(2, next, 1));
    }

    [Fact]
    public async Task TheHighestTier_HasNoNext()
    {
        _next = null;

        (await ViewAsync(_organiser)).Reward!.NextTier.ShouldBeNull();
    }

    /// <summary>AC 9. The basis decides: without an own item that can be ordered, the organiser's items have nothing to discount.</summary>
    [Theory]
    [InlineData(0, 100, RewardBasis.GroupSubtotal, OrganiserRewardKind.Instant, false, true)]
    [InlineData(0, 100, RewardBasis.OrganiserItemsSubtotal, OrganiserRewardKind.Instant, false, true)]
    [InlineData(0, 100, RewardBasis.GroupSubtotal, OrganiserRewardKind.Instant, true, true)]
    [InlineData(0, 100, RewardBasis.OrganiserItemsSubtotal, OrganiserRewardKind.Instant, true, false)]
    [InlineData(1, 100, RewardBasis.GroupSubtotal, OrganiserRewardKind.Instant, false, false)]
    [InlineData(0, 0, RewardBasis.GroupSubtotal, OrganiserRewardKind.Instant, false, false)]
    [InlineData(0, 100, RewardBasis.OrganiserItemsSubtotal, OrganiserRewardKind.Credit, true, false)]
    public async Task TheNote_ExplainsAnInstantRewardOfZero(long amount, long otherDiscounts, RewardBasis basis, OrganiserRewardKind kind, bool organiserHasNothing, bool note)
    {
        (_reward, _otherDiscounts) = (amount, otherDiscounts);
        _rules = _rules with { OrganiserReward = _rules.OrganiserReward with { Basis = basis, Kind = kind } };
        if (organiserHasNothing)
        {
            var organiser = _organiser with { Items = [new(SoldOut, 1, Now)] };
            _data.LoadAsync(GroupId, Now, Arg.Any<CancellationToken>()).Returns(new GroupData(
                GroupId, CampaignId, _rules, [], [organiser, _sara, _omar], new GroupHistory(0, new HashSet<Guid>(), new Dictionary<Guid, int>(), 0)));
        }

        var tier = (await ViewAsync(_organiser)).Reward!.CurrentTier.ShouldNotBeNull();

        tier.EstimatedAmount.ShouldBe(kind == OrganiserRewardKind.Credit ? 0 : amount);
        tier.NoteText.ShouldBe(note ? "المكافأة لا تُضاف الآن، لأن الخصومات الحالية أفضل لك أو وصلت للحد الأقصى" : null);
    }

    public enum Cause
    {
        TierReached,
        TierNotReached,
        NobodyCounts,
        OrganiserInactive,
        LimitReached,
        LimitReachedAndNobodyCounts,
    }

    /// <summary>AC 8 (D-075): only the limit sets the notice, for every member alike; the organiser reads it in another field.</summary>
    [Theory]
    [InlineData(Cause.TierReached, false)]
    [InlineData(Cause.TierNotReached, false)]
    [InlineData(Cause.NobodyCounts, false)]
    [InlineData(Cause.OrganiserInactive, false)]
    [InlineData(Cause.LimitReached, true)]
    [InlineData(Cause.LimitReachedAndNobodyCounts, true)]
    public async Task TheNoticeForFriends_HasOneCause(Cause cause, bool limitReached)
    {
        _tier = cause == Cause.TierReached ? _tier : null;
        _reasonOfSara = cause is Cause.NobodyCounts or Cause.LimitReachedAndNobodyCounts ? DisqualificationReason.CountedBefore : null;
        _noReward = cause == Cause.OrganiserInactive ? NoRewardReason.OrganiserInactive : limitReached ? NoRewardReason.OrganiserLimitReached : null;

        var organiser = await ViewAsync(_organiser);
        organiser.NoRewardText.ShouldBeNull();
        organiser.OrganiserLimitReached.ShouldBe(limitReached);
        (organiser.Reward!.CurrentTier is null, organiser.Reward.NextTier is null).ShouldBe((cause != Cause.TierReached, _noReward is not null));

        foreach (var viewer in new[] { _sara, _omar })
        {
            var view = await ViewAsync(viewer);
            view.NoRewardText.ShouldBe(limitReached ? "الطلب الجماعي ده مفيهوش مكافأة، ولسه ممكن إضافة منتجات" : null);
            (view.Reward, view.Totals, view.OrganiserLimitReached).ShouldBe((null, null, null));
        }
    }

    /// <summary>The notice is about the group; the own row still says whether this friend counts, because the minimum needs the friend.</summary>
    [Fact]
    public async Task TheOwnQualification_StaysNextToTheNotice()
    {
        _noReward = NoRewardReason.OrganiserLimitReached;

        (await ViewAsync(_sara)).Members[1].Qualification.ShouldBe(new GroupMemberQualification(GroupQualification.Qualifies, null));
        (await ViewAsync(_omar)).Members[2].Qualification.ShouldBe(new GroupMemberQualification(GroupQualification.NotEligible, "غير مؤهل لهذا العرض"));
    }

    [Theory]
    [InlineData(GroupOrderStatus.Open, -1, GroupOrderStatus.Expired, false)]
    [InlineData(GroupOrderStatus.Open, 0, GroupOrderStatus.Expired, false)]
    [InlineData(GroupOrderStatus.Expired, -60, GroupOrderStatus.Expired, false)]
    [InlineData(GroupOrderStatus.Cancelled, 60, GroupOrderStatus.Cancelled, false)]
    [InlineData(GroupOrderStatus.CheckedOut, 60, GroupOrderStatus.CheckedOut, true)]
    public async Task AGroupThatIsNotOpen_HasNoPriceAndNoDecision(GroupOrderStatus stored, int minutesLeft, GroupOrderStatus expected, bool hasItems)
    {
        _noReward = NoRewardReason.OrganiserLimitReached;
        _head = _head with { Status = stored, ExpiresAt = Now.AddMinutes(minutesLeft) };

        foreach (var viewer in new[] { _organiser, _sara })
        {
            var view = await ViewAsync(viewer);

            (view.Status, view.SecondsRemaining).ShouldBe((expected, 0));
            (view.CanManage, view.ViewerRole).ShouldBe((false, viewer.Role));
            (view.Reward, view.Totals, view.OrganiserLimitReached, view.NoRewardText).ShouldBe((null, null, null, null));
            view.Members.Select(m => m.ItemCount).ShouldBe(hasItems ? [2, 2, 0] : [0, 0, 0]);
            view.Members.ShouldAllBe(m => m.Subtotal == null && m.Qualification == null && m.Items == null);
            view.Members.Single(m => m.MemberId == viewer.MemberId).JoinedVia.ShouldBe(viewer.JoinedVia);
        }

        await _calculator.DidNotReceiveWithAnyArgs().PriceAsync(null!, Ct);
    }

    [Fact]
    public async Task AfterCheckout_OnlyTheOrganiserGetsTheOrder_AndEverybodyItsStatus()
    {
        var order = Guid.CreateVersion7();
        _head = _head with { Status = GroupOrderStatus.CheckedOut, OrderId = order };
        _orders.GetAsync(order, Arg.Any<CancellationToken>()).Returns(OrderStatusKind.Preparing);

        var (organiser, member) = (await ViewAsync(_organiser), await ViewAsync(_sara));

        (organiser.OrderId, organiser.OrderStatus).ShouldBe((order, OrderStatusKind.Preparing));
        (member.OrderId, member.OrderStatus).ShouldBe((null, OrderStatusKind.Preparing));
    }

    /// <summary>The quote with the code and the credit is another endpoint (B4), which only the organiser may call.</summary>
    [Fact]
    public async Task TheEstimate_HasNoCodeAndNoCredit()
    {
        await ViewAsync(_organiser);

        await _calculator.Received(1).PriceAsync(Arg.Is<CartQuoteInput>(i => i.PromoCode == null && !i.UseCredit), Arg.Any<CancellationToken>());
    }

    /// <summary>Its row still counts as an item; the lines after it stay with the right person.</summary>
    [Fact]
    public async Task AVariantTheCatalogueNoLongerKnows_IsLeftOut()
    {
        var organiser = _organiser with { Items = [new(Unknown, 1, Now), .. _organiser.Items] };
        _data.LoadAsync(GroupId, Now, Arg.Any<CancellationToken>()).Returns(new GroupData(
            GroupId, CampaignId, _rules, [], [organiser, _sara, _omar], new GroupHistory(0, new HashSet<Guid>(), new Dictionary<Guid, int>(), 0)));

        var view = await ViewAsync(_organiser);

        view.Members.Select(m => (m.ItemCount, m.Items!.Count, m.Subtotal)).ShouldBe([(3, 2, 4_000), (2, 2, 2_000), (0, 0, 0)]);
        view.Members[1].Items!.Select(i => i.VariantId).ShouldBe(_sara.Items.Select(i => i.VariantId));
    }

    [Fact]
    public async Task WithoutAName_TheRoleIsTheName()
    {
        _names[_organiser.CustomerId] = string.Empty;
        _names.Remove(_sara.CustomerId);

        var view = await ViewAsync(_omar);

        view.Organiser.FirstName.ShouldBe("صاحب الطلب");
        view.Members.Select(m => m.FirstName).ShouldBe(["صاحب الطلب", "صديق", "عمر"]);
    }

    [Fact]
    public async Task WhoIsNotInTheGroup_DoesNotFindIt()
    {
        (await Builder().BuildAsync(GroupId, Guid.CreateVersion7(), Ct)).Error.ShouldBe(GroupErrors.NotFound);
        (await Builder().BuildAsync(Guid.CreateVersion7(), _organiser.CustomerId, Ct)).Error.ShouldBe(GroupErrors.NotFound);
        await _groups.DidNotReceiveWithAnyArgs().GetHeadAsync(default, Ct);

        _groups.GetHeadAsync(GroupId, Arg.Any<CancellationToken>()).Returns((GroupHead?)null);
        (await Builder().BuildAsync(GroupId, _organiser.CustomerId, Ct)).Error.ShouldBe(GroupErrors.NotFound);
    }

    /// <summary>The other way round, a group cancelled in between would look open and without items.</summary>
    [Fact]
    public async Task TheStatus_IsReadAfterThePeople()
    {
        await ViewAsync(_organiser);

        Received.InOrder(() =>
        {
            _data.LoadAsync(GroupId, Now, Arg.Any<CancellationToken>());
            _groups.GetHeadAsync(GroupId, Arg.Any<CancellationToken>());
        });
    }

    [Theory]
    [InlineData(GroupOrderStatus.Open, 0.000001, 1)]
    [InlineData(GroupOrderStatus.Open, 1, 1)]
    [InlineData(GroupOrderStatus.Open, 1.000001, 2)]
    [InlineData(GroupOrderStatus.Open, 7_200, 7_200)]
    [InlineData(GroupOrderStatus.CheckedOut, 7_200, 0)]
    [InlineData(GroupOrderStatus.Cancelled, 7_200, 0)]
    [InlineData(GroupOrderStatus.Expired, -5, 0)]
    public void SecondsRemaining_IsRoundedUp(GroupOrderStatus status, double seconds, int expected) =>
        GroupViewBuilder.SecondsRemaining(status, Now.AddTicks((long)Math.Round(seconds * TimeSpan.TicksPerSecond)), Now).ShouldBe(expected);

    /// <summary>AC 4: only the three named reasons have an own text, and a new one gets the general text.</summary>
    [Fact]
    public void EveryReason_HasItsStatusAndText()
    {
        static (GroupQualification, string?) Of(DisqualificationReason? reason)
        {
            var result = GroupTexts.Qualification(new MemberEvaluation(Guid.CreateVersion7(), reason, 1_050, 0, 0), ParticipationRule.MinMemberSubtotal);
            return (result.Status, result.ReasonText);
        }

        Of(null).ShouldBe((GroupQualification.Qualifies, null));
        Enum.GetValues<DisqualificationReason>().Append((DisqualificationReason)99).ToDictionary(r => r, r => Of(r)).ShouldBe(new Dictionary<DisqualificationReason, (GroupQualification, string?)>
        {
            [DisqualificationReason.AccountInactive] = (GroupQualification.NotEligible, "غير مؤهل لهذا العرض"),
            [DisqualificationReason.HasDeliveredOrder] = (GroupQualification.NotEligible, "العرض للعملاء الجدد فقط"),
            [DisqualificationReason.CountedBefore] = (GroupQualification.NotEligible, "العرض للعملاء الجدد فقط"),
            [DisqualificationReason.PairLimitReached] = (GroupQualification.NotEligible, "غير مؤهل لهذا العرض"),
            [DisqualificationReason.DeviceSharedWithOrganiser] = (GroupQualification.NotEligible, "غير مؤهل لهذا العرض"),
            [DisqualificationReason.TooManyAccountsOnDevice] = (GroupQualification.NotEligible, "غير مؤهل لهذا العرض"),
            [DisqualificationReason.TemplateUnavailable] = (GroupQualification.NotEligible, "منتجات صاحب الطلب غير متاحة حالياً"),
            [DisqualificationReason.ParticipationNotMet] = (GroupQualification.NotYet, "أضف منتجات بقيمة 10.50 جنيه أخرى"),
            [DisqualificationReason.DeviceSharedWithMember] = (GroupQualification.NotEligible, "غير مؤهل لهذا العرض"),
            [(DisqualificationReason)99] = (GroupQualification.NotEligible, "غير مؤهل لهذا العرض"),
        });
    }

    [Theory]
    [InlineData(ParticipationRule.MinMemberSubtotal, 2_000, "أضف منتجات بقيمة 20 جنيه أخرى")]
    [InlineData(ParticipationRule.EligibleProducts, 1, "أضف قطعة واحدة أخرى من المنتجات المختارة")]
    [InlineData(ParticipationRule.EligibleProducts, 2, "أضف قطعتين أخرى من المنتجات المختارة")]
    [InlineData(ParticipationRule.EligibleProducts, 3, "أضف 3 قطع أخرى من المنتجات المختارة")]
    [InlineData(ParticipationRule.CopyOrganiserCart, 1, "ناقص منتج واحد من منتجات صاحب الطلب أو كمياتها")]
    [InlineData(ParticipationRule.CopyOrganiserCart, 2, "ناقص منتجين من منتجات صاحب الطلب أو كمياتها")]
    [InlineData(ParticipationRule.CopyOrganiserCart, 12, "ناقص 12 منتج من منتجات صاحب الطلب أو كمياتها")]
    public void WhatIsMissing_IsSaidInTheUnitOfTheRule(ParticipationRule rule, long missing, string expected) =>
        GroupTexts.Qualification(new MemberEvaluation(Guid.CreateVersion7(), DisqualificationReason.ParticipationNotMet, missing, 0, 0), rule)
            .ShouldBe(new GroupMemberQualification(GroupQualification.NotYet, expected));

    [Fact]
    public async Task Mine_ShowsTheStatusOfNow_AndAsksForTheNamesOnce()
    {
        var nameless = Guid.CreateVersion7();
        MyGroup Row(GroupOrderStatus status, int minutesLeft, Guid organiser, GroupMemberRole role) =>
            new(Guid.CreateVersion7(), "حملة", organiser, role, status, 3, Now.AddMinutes(minutesLeft), Now.AddHours(-1));
        MyGroup[] rows =
        [
            Row(GroupOrderStatus.Open, 2, _organiser.CustomerId, GroupMemberRole.Organiser), Row(GroupOrderStatus.Open, 0, _organiser.CustomerId, GroupMemberRole.Organiser),
            Row(GroupOrderStatus.CheckedOut, 2, nameless, GroupMemberRole.Member),
        ];
        _groups.ListMineAsync(_organiser.CustomerId, GroupOrderStatus.Open, Now, 2, 3, Arg.Any<CancellationToken>()).Returns(new PagedResponse<MyGroup>(rows, 2, 3, 6));

        var page = await new ListMyGroupOrdersHandler(_groups, _customers, new FakeTimeProvider(Now)).HandleAsync(new(_organiser.CustomerId, "open", 2, 3), Ct);

        (page.Page, page.PageSize, page.TotalCount).ShouldBe((2, 3, 6));
        page.Items.ShouldBe(
        [
            new(rows[0].Id, "حملة", "أحمد", GroupMemberRole.Organiser, GroupOrderStatus.Open, 3, Now.AddMinutes(2).UtcDateTime, 120, Now.AddHours(-1).UtcDateTime),
            new(rows[1].Id, "حملة", "أحمد", GroupMemberRole.Organiser, GroupOrderStatus.Expired, 3, Now.UtcDateTime, 0, Now.AddHours(-1).UtcDateTime),
            new(rows[2].Id, "حملة", "صاحب الطلب", GroupMemberRole.Member, GroupOrderStatus.CheckedOut, 3, Now.AddMinutes(2).UtcDateTime, 0, Now.AddHours(-1).UtcDateTime),
        ]);
        await _customers.Received(1).GetSummariesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2), Arg.Any<CancellationToken>());
    }

    /// <summary>The reader of the order status casts one enum to the other.</summary>
    [Fact]
    public void TheOrderStatusOfTheContract_IsThatOfTheOrders() =>
        Enum.GetValues<OrderStatusKind>().Select(s => ((int)s, s.ToString())).ShouldBe(
            Enum.GetValues<Zebda.Domain.Ordering.OrderStatus>().Select(s => ((int)s, s.ToString())));
}
