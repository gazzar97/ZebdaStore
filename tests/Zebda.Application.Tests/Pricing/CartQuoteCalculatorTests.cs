using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Pricing.Quotes;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Pricing;
using ContractDiscountSource = Zebda.Application.Pricing.Contracts.DiscountSource;

namespace Zebda.Application.Tests.Pricing;

public sealed class CartQuoteCalculatorTests
{
    private static readonly Guid CustomerId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly IPromotionReader _promotions = Substitute.For<IPromotionReader>();
    private readonly IPromoCodeReader _codes = Substitute.For<IPromoCodeReader>();
    private readonly ICustomerOrderHistory _history = Substitute.For<ICustomerOrderHistory>();
    private readonly IAppSettings _settings = Substitute.For<IAppSettings>();
    private readonly IRewardCreditReader _credit = Substitute.For<IRewardCreditReader>();

    public CartQuoteCalculatorTests()
    {
        _settings.GetDeliveryAsync(Arg.Any<CancellationToken>()).Returns(DeliverySettings.Default);
        _settings.GetDiscountCapAsync(Arg.Any<CancellationToken>()).Returns(DiscountCapSettings.Default);
        _promotions.GetLiveAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    private CartQuoteCalculator Calculator() => new(_promotions, _codes, _history, _settings, _credit, new FakeTimeProvider(Now));

    private static QuoteLineInput Line(int position, long price = 10_000, int quantity = 2, QuoteLineIssue? issue = null, long? sale = null) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), "منتج", "عبوة", null, [Guid.CreateVersion7()], price, sale, quantity, position, null,
            issue is null ? LineAvailability.Available : LineAvailability.Unavailable, issue);

    private PromoCodeSnapshot GivenCode(
        string code = "SAVE10",
        MarketingStatus status = MarketingStatus.Active,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        int? limitTotal = null,
        int perCustomer = 1,
        int redeemed = 0,
        bool newCustomersOnly = false,
        long? minSubtotal = null,
        bool stackable = true,
        int appliedByCustomer = 0)
    {
        var snapshot = new PromoCodeSnapshot(
            new PromoCodeRule(Guid.CreateVersion7(), code, DiscountType.Percent, 1000, minSubtotal, null, stackable),
            status,
            startsAt ?? Now.AddDays(-1),
            endsAt,
            limitTotal,
            perCustomer,
            redeemed,
            newCustomersOnly);
        _codes.FindAsync(code, Arg.Any<CancellationToken>()).Returns(snapshot);
        _codes.CountAppliedRedemptionsAsync(snapshot.Rule.Id, CustomerId, Arg.Any<CancellationToken>()).Returns(appliedByCustomer);
        return snapshot;
    }

    private async Task<Quote> QuoteAsync(string? code, bool useCredit = true, params QuoteLineInput[] lines) =>
        (await Calculator().PriceAsync(new CartQuoteInput(CustomerId, lines, code, useCredit), TestContext.Current.CancellationToken)).Quote;

    [Fact]
    public async Task NoCode_PricesTheCart_WithTheSettings()
    {
        var quote = await QuoteAsync(null, true, Line(0));

        quote.Subtotal.ShouldBe(20_000);
        quote.DiscountTotal.ShouldBe(0);
        quote.DeliveryFee.ShouldBe(2_500);
        quote.FreeDeliveryThreshold.ShouldBe(50_000);
        quote.FreeDeliveryRemaining.ShouldBe(30_000);
        quote.MinimumOrder.ShouldBe(15_000);
        quote.MeetsMinimumOrder.ShouldBeTrue();
        quote.CanCheckout.ShouldBeTrue();
        quote.Total.ShouldBe(22_500);
        quote.PromoCode.ShouldBeNull();
        await _codes.DidNotReceive().FindAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValidCode_IsApplied_AndNormalised()
    {
        var code = GivenCode();

        var quote = await QuoteAsync(" save 10 ", true, Line(0));

        quote.PromoCode.ShouldBe(new QuotePromoCode("SAVE10", QuotePromoCodeStatus.Applied, CartQuoteCalculator.AppliedMessage));
        quote.Discounts.ShouldHaveSingleItem().ShouldBe(new QuoteDiscount(ContractDiscountSource.PromoCode, code.Rule.Id, "كود الخصم SAVE10", 2_000));
        quote.Total.ShouldBe(20_500);
    }

    [Fact]
    public async Task MalformedCode_IsInvalid_WithoutALookup()
    {
        var quote = await QuoteAsync(" a! ", true, Line(0));

        quote.PromoCode.ShouldBe(new QuotePromoCode("A!", QuotePromoCodeStatus.Invalid, CartQuoteCalculator.InvalidMessage));
        await _codes.DidNotReceive().FindAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnknownCode_IsInvalid()
    {
        var quote = await QuoteAsync("NOPE1", true, Line(0));

        quote.PromoCode!.Status.ShouldBe(QuotePromoCodeStatus.Invalid);
        quote.Discounts.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(MarketingStatus.Draft, -1, null)]
    [InlineData(MarketingStatus.Paused, -1, null)]
    [InlineData(MarketingStatus.Ended, -1, null)]
    [InlineData(MarketingStatus.Active, 1, null)]
    [InlineData(MarketingStatus.Active, -2, -1)]
    public async Task CodeNotLive_IsInvalid(MarketingStatus status, int startDays, int? endDays)
    {
        GivenCode(status: status, startsAt: Now.AddDays(startDays), endsAt: endDays is { } e ? Now.AddDays(e) : null);

        var quote = await QuoteAsync("SAVE10", true, Line(0));

        quote.PromoCode!.Status.ShouldBe(QuotePromoCodeStatus.Invalid);
        quote.PromoCode.Message.ShouldBe(CartQuoteCalculator.InvalidMessage);
    }

    [Fact]
    public async Task TotalLimitReached_IsLimitReached()
    {
        GivenCode(limitTotal: 5, redeemed: 5);

        var quote = await QuoteAsync("SAVE10", true, Line(0));

        quote.PromoCode!.Status.ShouldBe(QuotePromoCodeStatus.LimitReached);
        quote.PromoCode.Message.ShouldBe(CartQuoteCalculator.LimitReachedMessage);
        quote.Discounts.ShouldBeEmpty();
    }

    [Fact]
    public async Task PerCustomerLimitReached_IsLimitReached()
    {
        GivenCode(limitTotal: 5, redeemed: 4, perCustomer: 2, appliedByCustomer: 2);

        var quote = await QuoteAsync("SAVE10", true, Line(0));

        quote.PromoCode!.Status.ShouldBe(QuotePromoCodeStatus.LimitReached);
    }

    [Fact]
    public async Task NewCustomersOnly_ForAReturningCustomer_IsNotApplicable()
    {
        GivenCode(newCustomersOnly: true);
        _history.HasNonCancelledOrderAsync(CustomerId, Arg.Any<CancellationToken>()).Returns(true);

        var quote = await QuoteAsync("SAVE10", true, Line(0));

        quote.PromoCode.ShouldBe(new QuotePromoCode("SAVE10", QuotePromoCodeStatus.NotApplicable, CartQuoteCalculator.NewCustomersOnlyMessage));
    }

    [Fact]
    public async Task NewCustomersOnly_ForANewCustomer_IsApplied()
    {
        GivenCode(newCustomersOnly: true);

        var quote = await QuoteAsync("SAVE10", true, Line(0));

        quote.PromoCode!.Status.ShouldBe(QuotePromoCodeStatus.Applied);
    }

    [Fact]
    public async Task MinSubtotalNotMet_IsNotApplicable()
    {
        GivenCode(minSubtotal: 30_000);

        var quote = await QuoteAsync("SAVE10", true, Line(0));

        quote.PromoCode.ShouldBe(new QuotePromoCode("SAVE10", QuotePromoCodeStatus.NotApplicable, CartQuoteCalculator.NotApplicableMessage));
    }

    [Fact]
    public async Task BetterNonStackablePromotion_MakesTheCodeNotCombinable()
    {
        GivenCode(stackable: false);
        var promotion = new PromotionRule(Guid.CreateVersion7(), "عرض الأسبوع", PromotionScope.Cart, [], DiscountType.Percent, 2000, null, null, 1, false);
        _promotions.GetLiveAsync(Now, Arg.Any<CancellationToken>()).Returns([promotion]);

        var quote = await QuoteAsync("SAVE10", true, Line(0));

        quote.PromoCode!.Status.ShouldBe(QuotePromoCodeStatus.NotCombinable);
        quote.PromoCode.Message.ShouldBe(CartQuoteCalculator.NotCombinableMessage);
        quote.Discounts.ShouldHaveSingleItem().Source.ShouldBe(ContractDiscountSource.Promotion);
    }

    [Fact]
    public async Task LinesWithAnIssue_AreListedButNotPriced_AndBlockCheckout()
    {
        var blocked = Line(0, price: 99_000, quantity: 1, issue: new QuoteLineIssue("cart.item_unavailable", "x"));

        var quote = await QuoteAsync(null, true, Line(1), blocked);

        quote.Lines.Select(l => l.VariantId).ShouldBe([blocked.VariantId, quote.Lines[1].VariantId]);
        quote.Lines[0].LineSubtotal.ShouldBe(99_000);
        quote.Subtotal.ShouldBe(20_000);
        quote.MeetsMinimumOrder.ShouldBeTrue();
        quote.CanCheckout.ShouldBeFalse();
    }

    [Fact]
    public async Task OnlyBlockedLines_DoNotReadPromotions()
    {
        await QuoteAsync(null, true, Line(0, issue: new QuoteLineIssue("cart.item_out_of_stock", "x")));

        await _promotions.DidNotReceive().GetLiveAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Credit_IsAlwaysReported_ButAppliedOnlyWhenUsed()
    {
        _credit.GetAvailableAsync(CustomerId, Arg.Any<CancellationToken>()).Returns(1_000);

        var used = await QuoteAsync(null, true, Line(0));
        used.CreditApplied.ShouldBe(1_000);
        used.CreditAvailable.ShouldBe(1_000);
        used.Total.ShouldBe(21_500);

        var unused = await QuoteAsync(null, false, Line(0));
        unused.CreditApplied.ShouldBe(0);
        unused.CreditAvailable.ShouldBe(1_000);
        unused.Total.ShouldBe(22_500);

        var empty = await QuoteAsync(null, false);
        empty.CreditAvailable.ShouldBe(1_000);
        empty.Total.ShouldBe(0);
    }

    [Theory]
    [InlineData(25_000, 0)]
    [InlineData(25_001, 2_500)]
    public async Task Credit_ChangesNeitherTheMinimumOrder_NorFreeDelivery(long freeThreshold, long expectedFee)
    {
        _credit.GetAvailableAsync(CustomerId, Arg.Any<CancellationToken>()).Returns(1_000_000);
        _settings.GetDeliveryAsync(Arg.Any<CancellationToken>()).Returns(new DeliverySettings(2_500, freeThreshold, MinOrder: 25_000));

        var quote = await QuoteAsync(null, true, Line(0, price: 25_000, quantity: 1));

        quote.CreditApplied.ShouldBe(25_000);
        quote.CreditAvailable.ShouldBe(1_000_000);
        quote.MeetsMinimumOrder.ShouldBeTrue();
        quote.DeliveryFee.ShouldBe(expectedFee);
        quote.Total.ShouldBe(expectedFee);
    }

    [Fact]
    public async Task SalePrice_IsTheLineSubtotal()
    {
        var quote = await QuoteAsync(null, true, Line(0, price: 10_000, quantity: 2, sale: 8_000));

        quote.Lines.Single().LineSubtotal.ShouldBe(16_000);
        quote.Subtotal.ShouldBe(16_000);
    }

    [Fact]
    public async Task EmptyCart_HasNoAmounts_AndCannotCheckout()
    {
        var quote = await QuoteAsync(null);

        quote.Lines.ShouldBeEmpty();
        quote.Subtotal.ShouldBe(0);
        quote.Total.ShouldBe(0);
        quote.MeetsMinimumOrder.ShouldBeFalse();
        quote.CanCheckout.ShouldBeFalse();
    }

    private static QuoteGroupReward Reward(
        GroupRewardValueType type = GroupRewardValueType.Percent,
        long value = 500,
        long maxAmount = 1_000_000,
        bool stackable = true,
        params int[]? positions) =>
        new(Guid.CreateVersion7(), "مكافأة الطلب الجماعي", type, value, maxAmount, stackable, positions);

    private Task<PricedQuote> PriceAsync(QuoteGroupReward? reward, params QuoteLineInput[] lines) =>
        Calculator().PriceAsync(new CartQuoteInput(CustomerId, lines, null, UseCredit: false, reward), TestContext.Current.CancellationToken);

    private void GivenCartPromotion() =>
        _promotions.GetLiveAsync(Now, Arg.Any<CancellationToken>())
            .Returns([new PromotionRule(Guid.CreateVersion7(), "عرض", PromotionScope.Cart, [], DiscountType.Percent, 1000, null, null, 1, true)]);

    private static (int, long)[] ByPosition(PricedQuote priced) => [.. priced.LineDiscounts.OrderBy(l => l.Key).Select(l => (l.Key, l.Value))];

    [Theory]
    [InlineData(GroupRewardValueType.Percent, 500, 1_000_000, 1_500)]
    [InlineData(GroupRewardValueType.Percent, 500, 700, 700)]
    [InlineData(GroupRewardValueType.Fixed, 500, 1_000_000, 500)]
    public async Task GroupReward_IsADiscountOfTheCampaign(GroupRewardValueType type, long value, long maxAmount, long expected)
    {
        var reward = Reward(type, value, maxAmount, positions: null);

        var priced = await PriceAsync(reward, Line(0), Line(1, quantity: 1));

        priced.Quote.Discounts.ShouldHaveSingleItem().ShouldBe(new QuoteDiscount(ContractDiscountSource.GroupReward, reward.SourceId, "مكافأة الطلب الجماعي", expected));
        priced.Quote.DiscountTotal.ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, ContractDiscountSource.Promotion, ContractDiscountSource.GroupReward)]
    [InlineData(false, ContractDiscountSource.Promotion)]
    public async Task GroupReward_KeepsItsStacking(bool stackable, params ContractDiscountSource[] expected)
    {
        GivenCartPromotion();

        var priced = await PriceAsync(Reward(stackable: stackable, positions: null), Line(0));

        priced.Quote.Discounts.Select(d => d.Source).ShouldBe(expected);
    }

    /// <summary>The positions are those of the input, also when a line before them is not priced.</summary>
    [Fact]
    public async Task GroupReward_IgnoresALineWithAnIssue()
    {
        var blocked = Line(0, issue: new QuoteLineIssue("cart.item_unavailable", "x"));

        ByPosition(await PriceAsync(Reward(positions: [0, 2]), blocked, Line(1), Line(2))).ShouldBe([(2, 1_000L)]);
        ByPosition(await PriceAsync(Reward(positions: [0]), blocked, Line(1), Line(2))).ShouldBeEmpty();
    }

    /// <summary>Example 4, with a promotion on both lines.</summary>
    [Fact]
    public async Task LineDiscounts_KeepTwoLinesOfOneVariantApart()
    {
        GivenCartPromotion();
        var first = Line(0, price: 3_333, quantity: 1);

        var priced = await PriceAsync(Reward(GroupRewardValueType.Fixed, 1_000, positions: [0]), first, first with { Position = 1, Quantity = 2 });

        // Promotion 333 and 667; the reward only on the first line.
        ByPosition(priced).ShouldBe([(0, 1_333L), (1, 667L)]);
        priced.LineDiscounts.Values.Sum().ShouldBe(priced.Quote.DiscountTotal);
    }

    [Fact]
    public async Task LineDiscounts_HaveNoEntryWithoutADiscount()
    {
        ByPosition(await PriceAsync(null, Line(0), Line(1))).ShouldBeEmpty();
        ByPosition(await PriceAsync(Reward(positions: [1]), Line(0), Line(1), Line(2))).ShouldBe([(1, 1_000L)]);
    }

    /// <summary>B2b verdict: an empty choice is «no line», not «all lines» as <c>null</c> is.</summary>
    [Fact]
    public async Task GroupReward_WithAnEmptyChoice_GivesNoDiscount()
    {
        var priced = await PriceAsync(Reward(positions: []), Line(0, 10_000, 1), Line(1, 5_000, 1), Line(2, 15_000, 1));

        priced.Quote.Discounts.ShouldBeEmpty();
        priced.LineDiscounts.ShouldBeEmpty();
        priced.Quote.Total.ShouldBe(32_500);
    }

    [Fact]
    public void GroupRewardValueType_HasTheNamesOfDiscountType() =>
        Enum.GetNames<GroupRewardValueType>().ShouldBe(Enum.GetNames<DiscountType>());

    /// <summary>The position is the key of the line discounts, so two lines with the same one would share a discount.</summary>
    [Theory]
    [InlineData(false, false)] // no discount
    [InlineData(true, false)] // a discount on one of the two
    [InlineData(false, true)] // one of the two has an issue
    [InlineData(true, true)]
    public async Task TwoLinesWithOnePosition_AreRefused_BeforeAnyPricing(bool discount, bool issue)
    {
        var first = Line(0);
        var second = Line(0, issue: issue ? new QuoteLineIssue("cart.item_unavailable", "x") : null);
        _promotions.GetLiveAsync(Now, Arg.Any<CancellationToken>()).Returns(
            discount ? [new PromotionRule(Guid.CreateVersion7(), "عرض", PromotionScope.Product, [first.ProductId], DiscountType.Percent, 1000, null, null, 1, true)] : []);

        (await Should.ThrowAsync<ArgumentException>(() => PriceAsync(null, first, second))).ParamName.ShouldBe("input");

        await _settings.DidNotReceive().GetDeliveryAsync(Arg.Any<CancellationToken>());
        await _promotions.DidNotReceive().GetLiveAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NullInput_Throws() =>
        await Should.ThrowAsync<ArgumentNullException>(() => Calculator().PriceAsync(null!, TestContext.Current.CancellationToken));
}
