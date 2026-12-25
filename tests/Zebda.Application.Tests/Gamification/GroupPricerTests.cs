using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Cart;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Gamification.Groups;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Pricing.Quotes;
using Zebda.Application.Rewards.Contracts;
using Zebda.Application.Tests.Cart;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Gamification.Groups;
using Zebda.Domain.Pricing;
using DiscountSource = Zebda.Application.Pricing.Contracts.DiscountSource;

namespace Zebda.Application.Tests.Gamification;

/// <summary>P5 B3b: lines, facts and price of a group with the real line checks, evaluator and pricing engine. The same examples run on PostgreSQL.</summary>
public sealed class GroupPricerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid CampaignId = Guid.CreateVersion7();
    private static readonly Guid Dairy = Guid.CreateVersion7();

    private readonly Dictionary<Guid, CatalogVariantSnapshot> _products = [];
    private readonly Dictionary<Guid, CustomerAccountStatus> _accounts = [];
    private readonly List<GroupPerson> _people = [];
    private readonly ICatalogVariantReader _catalog = Substitute.For<ICatalogVariantReader>();
    private readonly ICustomerOrderHistory _orders = Substitute.For<ICustomerOrderHistory>();
    private readonly IDeviceSignals _devices = Substitute.For<IDeviceSignals>();
    private readonly IRewardCreditReader _credit = Substitute.For<IRewardCreditReader>();
    private readonly IPromotionReader _promotions = Substitute.For<IPromotionReader>();
    private readonly Recorder _campaignType = new();
    private readonly GroupPricer _pricer;
    private GroupHistory _history = new(0, new HashSet<Guid>(), new Dictionary<Guid, int>(), 0);

    public GroupPricerTests()
    {
        var time = new FakeTimeProvider(Now);
        _catalog.GetSnapshotsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Now, Arg.Any<CancellationToken>())
            .Returns(c => _products.Values.Where(p => c.Arg<IReadOnlyCollection<Guid>>().Contains(p.VariantId)).ToList());
        var customers = Substitute.For<ICustomerDirectory>();
        customers.GetSummariesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<IReadOnlyCollection<Guid>>()
            .Where(_accounts.ContainsKey).ToDictionary(id => id, id => new CustomerSummary(id, "سارة", _accounts[id])));
        _orders.GetCustomersWithDeliveredOrderAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid>());
        _devices.GetCustomersAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, IReadOnlySet<Guid>>());
        _promotions.GetLiveAsync(Now, Arg.Any<CancellationToken>()).Returns([]);
        var settings = Substitute.For<IAppSettings>();
        settings.GetDeliveryAsync(Arg.Any<CancellationToken>()).Returns(DeliverySettings.Default);
        settings.GetDiscountCapAsync(Arg.Any<CancellationToken>()).Returns(DiscountCapSettings.Default);
        _pricer = new(
            _campaignType,
            new OrderLineEvaluator(_catalog, time, NullLogger<OrderLineEvaluator>.Instance),
            new CartQuoteCalculator(_promotions, Substitute.For<IPromoCodeReader>(), _orders, settings, _credit, time),
            customers,
            _orders,
            _devices,
            _catalog,
            Options.Create(new FraudOptions { MaxAccountsPerDevice = 4, MaxWebJoinsPerIp = 6, SignalsToFlag = 3 }),
            time);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CampaignRules Rules(
        RewardBasis basis = RewardBasis.GroupSubtotal,
        RewardValueType type = RewardValueType.Percent,
        OrganiserRewardKind kind = OrganiserRewardKind.Instant,
        long first = 500,
        long minimum = 10_000,
        ParticipationRule participation = ParticipationRule.MinMemberSubtotal)
    {
        var rules = GroupTestWorld.Rules(rule: participation);
        return rules with
        {
            Participation = rules.Participation with { MinMemberSubtotal = minimum },
            OrganiserReward = rules.OrganiserReward with
            {
                Kind = kind,
                ValueType = type,
                Basis = basis,
                Tiers = [new() { QualifyingMembers = 1, Value = first }, new() { QualifyingMembers = 2, Value = first + 300 }, new() { QualifyingMembers = 4, Value = first + 700 }],
            },
        };
    }

    private Guid Product(long price, long? sale = null, int stock = 1_000, int? maxPerOrder = null, bool orderable = true, Guid? category = null)
    {
        var product = CartHandlerTests.Snapshot(null, stock, maxPerOrder, orderable, price: price, sale: sale);
        product = category is { } id ? product with { CategoryPath = [id] } : product;
        _products[product.VariantId] = product;
        return product.VariantId;
    }

    /// <summary>The first is the organiser. Everybody has an active account and a phone of their own.</summary>
    private GroupPerson Person(string? device = "own", params (Guid Variant, int Quantity)[] items)
    {
        var minute = _people.Count;
        var person = new GroupPerson(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            minute == 0 ? GroupMemberRole.Organiser : GroupMemberRole.Member,
            JoinChannel.App,
            Now.AddMinutes(minute),
            device == "own" ? $"phone-{minute}" : device,
            [.. items.Select((i, n) => new GroupItem(i.Variant, i.Quantity, Now.AddMinutes(minute).AddSeconds(n)))]);
        _people.Add(person);
        _accounts[person.CustomerId] = CustomerAccountStatus.Active;
        return person;
    }

    private GroupPerson Person(params (Guid Variant, int Quantity)[] items) => Person("own", items);

    private Task<GroupPricing> PriceAsync(CampaignRules? rules = null, IReadOnlyList<TemplateItem>? template = null, string? promoCode = null, bool useCredit = false) =>
        _pricer.PriceAsync(new GroupData(Guid.CreateVersion7(), CampaignId, rules ?? Rules(), template ?? [], _people, _history), promoCode, useCredit, Ct);

    private static List<(int Position, Guid Member, Guid Variant, bool Issue)> Lines(GroupPricing pricing) =>
        [.. pricing.Lines.Select(l => (l.Position, l.MemberId, l.Input.VariantId, l.Input.Issue is not null))];

    private void GivenTheDairyPromotion() => _promotions.GetLiveAsync(Now, Arg.Any<CancellationToken>())
        .Returns([new PromotionRule(Guid.CreateVersion7(), "عرض الألبان", PromotionScope.Category, [Dairy], DiscountType.Percent, 1000, null, null, 1, true)]);

    /// <summary>Examples 1 and 2 (08 §5.1).</summary>
    [Theory]
    [InlineData(8_000, 1, 500, 3_150, 59_850)]
    [InlineData(10_000, 2, 800, 5_200, 59_800)]
    public async Task Examples1And2(long ofC, int count, long tier, long reward, long total)
    {
        GivenTheDairyPromotion();
        Person("phone-a", (Product(20_000, category: Dairy), 1), (Product(10_000), 1));
        Person((Product(15_000), 1));
        Person((Product(ofC), 1));
        Person("phone-a", (Product(12_000), 1));

        var pricing = await PriceAsync();

        (pricing.Evaluation.QualifyingMembers, pricing.Evaluation.Tier!.Value, pricing.OrganiserReward, pricing.Priced.Quote.Total).ShouldBe((count, tier, reward, total));
        var discount = pricing.Priced.Quote.Discounts.Single(d => d.Source == DiscountSource.GroupReward);
        (discount.SourceId, discount.Label, discount.Amount).ShouldBe((CampaignId, "مكافأة الطلب الجماعي", reward));
        pricing.Evaluation.Members.Select(m => (m.MemberId, m.Reason, m.Missing)).ShouldBe(
        [
            (_people[1].MemberId, null, 0),
            (_people[2].MemberId, count == 2 ? null : DisqualificationReason.ParticipationNotMet, 10_000 - ofC),
            (_people[3].MemberId, DisqualificationReason.DeviceSharedWithOrganiser, 0),
        ]);
    }

    /// <summary>Example 3: the same product of two people, after a line that cannot be ordered.</summary>
    [Theory]
    [InlineData(RewardValueType.Percent, 500, RewardBasis.GroupSubtotal, 500, 167, 333)] // 3a
    [InlineData(RewardValueType.Percent, 500, RewardBasis.OrganiserItemsSubtotal, 167, 167, 0)]
    [InlineData(RewardValueType.Fixed, 1_000, RewardBasis.GroupSubtotal, 1_000, 333, 667)] // 3b
    [InlineData(RewardValueType.Fixed, 1_000, RewardBasis.OrganiserItemsSubtotal, 1_000, 1_000, 0)]
    public async Task Example3_TheRewardIsOnLines_NotOnVariants(RewardValueType type, long value, RewardBasis basis, long reward, long ofA, long ofB)
    {
        var (gone, shared) = (Product(5_000, orderable: false), Product(3_333));
        var a = Person((gone, 1), (shared, 1));
        var b = Person((shared, 2));

        var pricing = await PriceAsync(Rules(basis, type, first: value, minimum: 5_000));

        Lines(pricing).ShouldBe([(0, a.MemberId, gone, true), (1, a.MemberId, shared, false), (2, b.MemberId, shared, false)]);
        pricing.Priced.Quote.Lines.Select(l => (l.VariantId, l.Quantity)).ShouldBe([(gone, 1), (shared, 1), (shared, 2)]);
        (pricing.Priced.Quote.Subtotal, pricing.OrganiserReward).ShouldBe((9_999, reward));
        (pricing.Priced.LineDiscounts.GetValueOrDefault(0), pricing.Priced.LineDiscounts.GetValueOrDefault(1), pricing.Priced.LineDiscounts.GetValueOrDefault(2)).ShouldBe((0, ofA, ofB));
    }

    /// <summary>Example 3c: none of the organiser's lines can be ordered, so nothing is discounted, the friend's items neither.</summary>
    [Theory]
    [InlineData(RewardValueType.Percent, 500)]
    [InlineData(RewardValueType.Fixed, 1_000)]
    public async Task Example3c_WithoutItemsOfTheOrganiser_ThereIsNoReward(RewardValueType type, long value)
    {
        Person((Product(5_000, orderable: false), 1));
        Person((Product(3_333), 2));

        var pricing = await PriceAsync(Rules(RewardBasis.OrganiserItemsSubtotal, type, first: value, minimum: 5_000));

        pricing.Evaluation.Tier!.Value.ShouldBe(value);
        pricing.Priced.Quote.Discounts.ShouldBeEmpty();
        pricing.OrganiserReward.ShouldBe(0);
    }

    /// <summary>As example 1 with credit: the order does not get cheaper, and the promotion lowers the basis.</summary>
    [Theory]
    [InlineData(RewardBasis.GroupSubtotal, 3_150)]
    [InlineData(RewardBasis.OrganiserItemsSubtotal, 1_400)]
    public async Task ACreditReward_LeavesTheQuoteAsItIs(RewardBasis basis, long credit)
    {
        GivenTheDairyPromotion();
        Person("phone-a", (Product(20_000, category: Dairy), 1), (Product(10_000), 1), (Product(4_000, orderable: false), 1));
        Person((Product(15_000), 1));
        Person((Product(20_000), 1), (Product(9_000, stock: 0), 1));
        _accounts.Remove(_people[2].CustomerId);

        var pricing = await PriceAsync(Rules(basis, kind: OrganiserRewardKind.Credit));

        pricing.Priced.Quote.Discounts.ShouldHaveSingleItem().Source.ShouldBe(DiscountSource.Promotion);
        (pricing.Priced.Quote.Total, pricing.OrganiserReward).ShouldBe((63_000, credit));
    }

    /// <summary>Example 4 and AC 6: the lines of a friend without an active account stay in every amount.</summary>
    [Theory]
    [InlineData(CustomerAccountStatus.Active, 800, 5_200)]
    [InlineData(CustomerAccountStatus.PendingDeletion, 500, 3_250)]
    [InlineData(CustomerAccountStatus.Blocked, 500, 3_250)]
    [InlineData(CustomerAccountStatus.Deleted, 500, 3_250)]
    [InlineData(null, 500, 3_250)]
    public async Task Example4_OnlyActiveAccountsCount(CustomerAccountStatus? status, long tier, long reward)
    {
        Person((Product(30_000), 1));
        var b = Person((Product(15_000), 1));
        Person((Product(20_000), 1));
        SetAccount(b, status);

        var pricing = await PriceAsync();

        pricing.Evaluation.Members[0].Reason.ShouldBe(status == CustomerAccountStatus.Active ? null : DisqualificationReason.AccountInactive);
        (pricing.Evaluation.Tier!.Value, pricing.OrganiserReward, pricing.Priced.Quote.Subtotal).ShouldBe((tier, reward, 65_000));
    }

    [Theory]
    [InlineData(CustomerAccountStatus.PendingDeletion)]
    [InlineData(CustomerAccountStatus.Blocked)]
    [InlineData(CustomerAccountStatus.Deleted)]
    [InlineData(null)]
    public async Task AnOrganiserWithoutAnActiveAccount_GetsNothing(CustomerAccountStatus? status)
    {
        var a = Person((Product(30_000), 1));
        Person((Product(15_000), 1));
        SetAccount(a, status);

        var pricing = await PriceAsync();

        (pricing.Evaluation.NoReward, pricing.OrganiserReward, pricing.Priced.Quote.Subtotal).ShouldBe((NoRewardReason.OrganiserInactive, 0, 45_000));
    }

    private void SetAccount(GroupPerson person, CustomerAccountStatus? status)
    {
        _accounts.Remove(person.CustomerId);
        if (status is { } known)
        {
            _accounts[person.CustomerId] = known;
        }
    }

    /// <summary>D-076: every line of the variant shows the same text, with the code of the cart; other lines have no issue.</summary>
    [Theory]
    [InlineData(1_000, null, false, "cart.item_unavailable", "هذا المنتج غير متاح حالياً، احذفه من السلة")]
    [InlineData(0, null, true, "cart.item_out_of_stock", "نفدت الكمية من هذا المنتج حالياً، احذفه من السلة")]
    [InlineData(5, null, true, "cart.item_out_of_stock", "إجمالي الكمية في الطلب الجماعي غير متوفر حالياً، قلّل الكمية أو احذف المنتج")]
    [InlineData(1_000, 5, true, "cart.max_per_order_exceeded", "إجمالي الكمية في الطلب الجماعي أكبر من الحد المسموح لهذا المنتج (5)")]
    public async Task AnIssue_IsOnEveryLineOfTheVariant_WithTheTextOfAGroup(int stock, int? maxPerOrder, bool orderable, string code, string message)
    {
        var (shared, fine) = (Product(20_000, stock: stock, maxPerOrder: maxPerOrder, orderable: orderable), Product(1_000));
        Person((shared, 3), (fine, 1));
        Person((shared, 3));

        var pricing = await PriceAsync();

        var issue = new QuoteLineIssue(code, message);
        pricing.Lines.Select(l => l.Input.Issue).ShouldBe([issue, null, issue]);
        pricing.Priced.Quote.Lines.Select(l => l.Issue).ShouldBe([issue, null, issue]);
        (pricing.Priced.Quote.Subtotal, pricing.Priced.Quote.CanCheckout).ShouldBe((1_000, false));
        var member = pricing.Evaluation.Members.ShouldHaveSingleItem();
        (member.Reason, member.ItemsSubtotal).ShouldBe((DisqualificationReason.ParticipationNotMet, 0));
    }

    /// <summary>AC 12: the unknown variant is the organiser's, so a line found by its position in the quote would belong to the wrong person.</summary>
    [Fact]
    public async Task AnUnknownVariant_IsLeftOut_AndEveryLineKeepsItsPerson()
    {
        var (rice, oil, salt) = (Product(1_000), Product(2_000), Product(3_000));
        var a = Person((rice, 1), (Guid.CreateVersion7(), 1), (oil, 1));
        var b = Person((oil, 1), (salt, 1));
        var c = Person((rice, 2));

        var pricing = await PriceAsync();

        Lines(pricing).ShouldBe([(0, a.MemberId, rice, false), (1, a.MemberId, oil, false), (2, b.MemberId, oil, false), (3, b.MemberId, salt, false), (4, c.MemberId, rice, false)]);
        pricing.Lines.Select(l => l.CustomerId).ShouldBe([a.CustomerId, a.CustomerId, b.CustomerId, b.CustomerId, c.CustomerId]);
        pricing.Lines.Select(l => l.Snapshot).ShouldBe([_products[rice], _products[oil], _products[oil], _products[salt], _products[rice]]);
        pricing.Priced.Quote.Lines.Select(l => l.VariantId).ShouldBe([rice, oil, oil, salt, rice]);
        pricing.Evaluation.Members.Select(m => (m.MemberId, m.ItemsSubtotal)).ShouldBe([(b.MemberId, 5_000), (c.MemberId, 2_000)]);
    }

    /// <summary>Every fact reaches the evaluation at the person it is about.</summary>
    [Fact]
    public async Task TheFacts_ArePassedOnAsTheyAre()
    {
        var category = Guid.CreateVersion7();
        var variant = Product(3_000, sale: 2_500, category: category);
        var a = Person("phone-a", (Product(1_000), 1));
        var b = Person("phone-b", (variant, 3));
        var c = Person(device: null);
        var d = Person("phone-d");
        _orders.GetCustomersWithDeliveredOrderAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { b.CustomerId, a.CustomerId });
        _history = new(2, new HashSet<Guid> { c.CustomerId }, new Dictionary<Guid, int> { [d.CustomerId] = 1 }, 4);
        var strangers = new HashSet<Guid> { Guid.CreateVersion7(), Guid.CreateVersion7() };
        _devices.GetCustomersAsync(
                Arg.Is<IReadOnlyCollection<string>>(h => h.Order().SequenceEqual(new[] { "phone-b", "phone-d" })), Now.AddDays(-30), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, IReadOnlySet<Guid>> { ["phone-b"] = new HashSet<Guid>(strangers) { b.CustomerId }, ["phone-d"] = strangers });
        SetAccount(d, CustomerAccountStatus.Blocked);
        var rules = Rules();

        await PriceAsync(rules);

        var input = _campaignType.Input!;
        input.Rules.ShouldBeSameAs(rules);
        input.Organiser.ShouldBe(new OrganiserFacts(IsAccountInactive: false, 2, "phone-a"));
        input.Members.Select(m => m with { Lines = [] }).ShouldBe(
        [
            new(b.MemberId, b.JoinedAt, false, HasDeliveredOrder: true, false, 0, "phone-b", AccountsOnDevice: 3, []),
            new(c.MemberId, c.JoinedAt, false, false, CountedBefore: true, 0, null, AccountsOnDevice: 0, []),
            new(d.MemberId, d.JoinedAt, IsAccountInactive: true, false, false, TimesRewardedWithOrganiser: 1, "phone-d", AccountsOnDevice: 3, []), // D's own row is old
        ]);
        input.Members[0].Lines.ShouldHaveSingleItem().ShouldBe(new MemberLine(variant, _products[variant].ProductId, _products[variant].CategoryPath, 3, 7_500, HasIssue: false));
        input.Members.Skip(1).ShouldAllBe(m => m.Lines.Count == 0);
        input.Template.ShouldBeEmpty();
        input.WebJoinsFromOneIp.ShouldBe(4);
        input.Limits.ShouldBe(new FraudLimits(4, 6, 3));
    }

    /// <summary>Facts 7: in stock and orderable; an unknown variant is not available. The other rules do not read the products of the template.</summary>
    [Fact]
    public async Task TheTemplate_IsReadOnlyForACopiedCart()
    {
        var (fine, soldOut, inactive, unknown) = (Product(1_000, stock: 1), Product(1_000, stock: 0), Product(1_000, orderable: false), Guid.CreateVersion7());
        TemplateItem[] template = [new(fine, 9), new(soldOut, 1), new(inactive, 2), new(unknown, 3)];
        Person((fine, 1));

        await PriceAsync(Rules(participation: ParticipationRule.CopyOrganiserCart), template);

        _campaignType.Input!.Template.ShouldBe([new(fine, 9, true), new(soldOut, 1, false), new(inactive, 2, false), new(unknown, 3, false)]);
        await _catalog.ReceivedWithAnyArgs(2).GetSnapshotsAsync(default!, default, Ct);

        _catalog.ClearReceivedCalls();
        await PriceAsync(Rules(participation: ParticipationRule.EligibleProducts), template);

        _campaignType.Input!.Template.ShouldBeEmpty();
        await _catalog.ReceivedWithAnyArgs(1).GetSnapshotsAsync(default!, default, Ct);
    }

    /// <summary>AC 11: the organiser's credit, only when asked for; the friend's 9,000 are never used.</summary>
    [Fact]
    public async Task Credit_IsTheOrganisers()
    {
        var a = Person((Product(30_000), 1));
        var b = Person((Product(5_000), 1));
        _credit.GetAvailableAsync(a.CustomerId, Arg.Any<CancellationToken>()).Returns(700);
        _credit.GetAvailableAsync(b.CustomerId, Arg.Any<CancellationToken>()).Returns(9_000);

        (await PriceAsync(useCredit: true)).Priced.Quote.CreditApplied.ShouldBe(700);
        (await PriceAsync()).Priced.Quote.CreditApplied.ShouldBe(0);
    }

    [Fact]
    public async Task AGroupWithoutAnyItem_HasAPriceOfZero()
    {
        Person();
        Person();

        var pricing = await PriceAsync();

        (pricing.Lines.Count, pricing.Priced.Quote.Subtotal, pricing.OrganiserReward).ShouldBe((0, 0, 0));
        pricing.Evaluation.Members.ShouldHaveSingleItem().Missing.ShouldBe(10_000);
    }

    /// <summary>The real rules; keeps what they were asked.</summary>
    private sealed class Recorder : ICampaignType
    {
        private readonly GroupOrderCampaignType _real = new();

        public GroupEvaluationInput? Input { get; private set; }

        public CampaignType Type => _real.Type;

        public CampaignRulesCheck Validate(CampaignRules rules, CampaignContext context) => _real.Validate(rules, context);

        public string Summarise(CampaignRules rules) => _real.Summarise(rules);

        public GroupEvaluation Evaluate(GroupEvaluationInput input)
        {
            Input = input;
            return _real.Evaluate(input);
        }
    }
}
