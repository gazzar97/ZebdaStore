using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Application.Abstractions;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Application.Ordering.Checkout;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Ordering;
using static Zebda.Application.Tests.Ordering.OrderingTestData;
using CatalogStockLine = Zebda.Application.Catalog.Contracts.OrderStockLine;

namespace Zebda.Application.Tests.Ordering;

/// <summary>P4 AC 3–6 at the handler level: order of the steps, checks, rollback and the <c>quote</c> extension.</summary>
public sealed class PlaceOrderHandlerTests
{
    private static readonly Guid CustomerId = Guid.CreateVersion7();
    private static readonly Guid AddressId = Guid.CreateVersion7();

    private readonly FakeTimeProvider _time = new(Now);
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly ICheckoutCustomerLock _customerLock = Substitute.For<ICheckoutCustomerLock>();
    private readonly ICartCheckout _cart = Substitute.For<ICartCheckout>();
    private readonly IOrderStock _stock = Substitute.For<IOrderStock>();
    private readonly IPromoCodeRedemptions _redemptions = Substitute.For<IPromoCodeRedemptions>();
    private readonly IRewardLedger _rewards = Substitute.For<IRewardLedger>();
    private readonly IOrderNumberGenerator _numbers = Substitute.For<IOrderNumberGenerator>();
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IOutbox _outbox = Substitute.For<IOutbox>();
    private readonly Quote _freshQuote = Quote(empty: true);

    public PlaceOrderHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _customerLock.LockForCheckoutAsync(CustomerId, AddressId, Arg.Any<CancellationToken>()).Returns(Customer());
        _cart.PriceLockedCartAsync(CustomerId, Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(CheckoutPricing(Quote()));
        _cart.QuoteAsync(CustomerId, Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_freshQuote);
        _stock.TryDecrementAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyList<CatalogStockLine>>(), Arg.Any<CancellationToken>()).Returns(true);
        _redemptions.TryRedeemAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<long>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(true);
        _rewards.TrySpendAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(true);
        _numbers.NextAsync(Arg.Any<CancellationToken>()).Returns("ZB-260001");
    }

    private PlaceOrderHandler Handler() => new(_unitOfWork, _customerLock, _cart, _stock, _redemptions, _rewards, _numbers, _orders, _outbox, _time);

    private Task<Result<PlaceOrderResponse>> PlaceAsync(string? promoCode = null, long expectedTotal = Total, bool? useCredit = null, string? notes = null) =>
        Handler().HandleAsync(
            new PlaceOrderCommand(CustomerId, "key-1", new PlaceOrderRequest(AddressId, promoCode, useCredit, notes, expectedTotal)),
            TestContext.Current.CancellationToken);

    [Fact]
    public async Task HappyPath_LocksInOrder_PlacesTheOrder_ClearsTheCart_AndCommits()
    {
        Order? added = null;
        _orders.When(o => o.Add(Arg.Any<Order>())).Do(c => added = c.Arg<Order>());

        var result = await PlaceAsync(notes: "  الدور التالت  ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.OrderNumber.ShouldBe("ZB-260001");
        result.Value.Status.ShouldBe(OrderStatus.Pending);
        result.Value.Total.ShouldBe(Total);
        added.ShouldNotBeNull();
        result.Value.OrderId.ShouldBe(added.Id);
        added.CustomerName.ShouldBe("أحمد علي");
        added.CustomerPhone.ShouldBe("+201001234567");
        added.Notes.ShouldBe("الدور التالت");
        added.PromoCode.ShouldBeNull();
        added.IdempotencyKey.ShouldBe("key-1");
        added.DeliveryAddress.LatitudeMicrodegrees.ShouldBe(30_056_100);
        added.Items.Single().Sku.ShouldBe("MLK-1L");
        added.Items.Single().LineDiscount.ShouldBe(Discount);
        added.Discounts.Single().Source.ShouldBe(OrderDiscountSource.Promotion);
        added.History.Single().ActorType.ShouldBe(OrderActorType.Customer);

        Received.InOrder(() =>
        {
            _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>());
            _customerLock.LockForCheckoutAsync(CustomerId, AddressId, Arg.Any<CancellationToken>());
            _cart.PriceLockedCartAsync(CustomerId, null, true, Arg.Any<CancellationToken>());
            _stock.TryDecrementAsync(added.Id, Arg.Is<IReadOnlyList<CatalogStockLine>>(l => l.Single().VariantId == VariantId && l.Single().Quantity == 2), Arg.Any<CancellationToken>());
            _numbers.NextAsync(Arg.Any<CancellationToken>());
            _orders.Add(added);
            _cart.ClearAsync(CustomerId, Arg.Any<CancellationToken>());
            _outbox.Enqueue(Arg.Is<OrderPlaced>(e => e.OrderId == added.Id && e.Total == Total && e.OrderNumber == "ZB-260001"));
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _transaction.CommitAsync(Arg.Any<CancellationToken>());
        });
        await _redemptions.DidNotReceiveWithAnyArgs().TryRedeemAsync(default, default, default, default, default, Arg.Any<CancellationToken>());
        await _rewards.DidNotReceiveWithAnyArgs().TrySpendAsync(default, default, default, Arg.Any<CancellationToken>());
        await _cart.DidNotReceiveWithAnyArgs().QuoteAsync(default, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AppliedCode_IsRedeemed_AndStoredOnTheOrder()
    {
        var promoCodeId = Guid.CreateVersion7();
        var discounts = new[]
        {
            new QuoteDiscount(DiscountSource.Promotion, PromotionId, "عرض", 640),
            new QuoteDiscount(DiscountSource.PromoCode, promoCodeId, "كود ZEBDA10", 576),
        };
        var quote = Quote(promo: new QuotePromoCode("ZEBDA10", QuotePromoCodeStatus.Applied, "تم"), discounts: discounts);
        _cart.PriceLockedCartAsync(CustomerId, "zebda10", true, Arg.Any<CancellationToken>()).Returns(CheckoutPricing(quote, promoCodeId, 576, lineDiscount: 1216));
        Order? added = null;
        _orders.When(o => o.Add(Arg.Any<Order>())).Do(c => added = c.Arg<Order>());

        var result = await PlaceAsync("zebda10", expectedTotal: quote.Total);

        result.IsSuccess.ShouldBeTrue();
        added!.PromoCode.ShouldBe("ZEBDA10");
        added.Discounts.Select(d => d.Source).ShouldBe([OrderDiscountSource.Promotion, OrderDiscountSource.PromoCode]);
        await _redemptions.Received(1).TryRedeemAsync(promoCodeId, CustomerId, added.Id, 576, Now, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Credit_IsARewardCreditDiscountRow()
    {
        var quote = Quote(creditApplied: 300);
        _cart.PriceLockedCartAsync(CustomerId, null, true, Arg.Any<CancellationToken>()).Returns(CheckoutPricing(quote));
        Order? added = null;
        _orders.When(o => o.Add(Arg.Any<Order>())).Do(c => added = c.Arg<Order>());

        (await PlaceAsync(expectedTotal: quote.Total)).IsSuccess.ShouldBeTrue();

        added!.CreditApplied.ShouldBe(300);
        added.Discounts.Last().Source.ShouldBe(OrderDiscountSource.RewardCredit);
        added.Discounts.Last().Label.ShouldBe(PlaceOrderHandler.RewardCreditLabel);
        added.Discounts.Last().Amount.ShouldBe(300);
    }

    /// <summary>After the promo redemption (lock order) and before the order is tracked (the ledger saves the DbContext).</summary>
    [Fact]
    public async Task Credit_IsSpentAfterTheRedemption_AndBeforeTheOrderIsAdded()
    {
        var promoCodeId = Guid.CreateVersion7();
        var quote = Quote(creditApplied: 300, promo: new QuotePromoCode("ZEBDA10", QuotePromoCodeStatus.Applied, "تم"));
        _cart.PriceLockedCartAsync(CustomerId, "ZEBDA10", true, Arg.Any<CancellationToken>()).Returns(CheckoutPricing(quote, promoCodeId, 500));

        var result = await PlaceAsync("ZEBDA10", expectedTotal: quote.Total);

        var orderId = result.Value.OrderId;
        Received.InOrder(() =>
        {
            _stock.TryDecrementAsync(orderId, Arg.Any<IReadOnlyList<CatalogStockLine>>(), Arg.Any<CancellationToken>());
            _redemptions.TryRedeemAsync(promoCodeId, CustomerId, orderId, 500, Now, Arg.Any<CancellationToken>());
            _rewards.TrySpendAsync(CustomerId, orderId, 300, Arg.Any<CancellationToken>());
            _orders.Add(Arg.Is<Order>(o => o.Id == orderId));
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _transaction.CommitAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task RefusedCredit_IsPriceChanged_WithQuote_AndRollsBack()
    {
        var quote = Quote(creditApplied: 300);
        _cart.PriceLockedCartAsync(CustomerId, null, true, Arg.Any<CancellationToken>()).Returns(CheckoutPricing(quote));
        _rewards.TrySpendAsync(CustomerId, Arg.Any<Guid>(), 300, Arg.Any<CancellationToken>()).Returns(false);

        var result = await PlaceAsync(expectedTotal: quote.Total);

        result.Error.Code.ShouldBe(CheckoutErrors.PriceChanged.Code);
        result.Error.Extensions![CheckoutErrors.QuoteExtension].ShouldBeSameAs(_freshQuote);
        _orders.DidNotReceiveWithAnyArgs().Add(default!);
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        Received.InOrder(() =>
        {
            _transaction.DisposeAsync();
            _cart.QuoteAsync(CustomerId, null, true, Arg.Any<CancellationToken>());
        });
    }

    [Theory]
    [InlineData(CustomerAccountStatus.Blocked, "customer.blocked")]
    [InlineData(CustomerAccountStatus.PendingDeletion, "common.unauthorized")]
    [InlineData(CustomerAccountStatus.Deleted, "common.unauthorized")]
    public async Task InactiveCustomer_FailsLikeTheAccessCheck_WithoutQuote(CustomerAccountStatus status, string code)
    {
        _customerLock.LockForCheckoutAsync(CustomerId, AddressId, Arg.Any<CancellationToken>()).Returns(Customer(status));

        var result = await PlaceAsync();

        result.Error.Code.ShouldBe(code);
        result.Error.Extensions.ShouldBeNull();
        await _cart.DidNotReceiveWithAnyArgs().PriceLockedCartAsync(default, default, default, Arg.Any<CancellationToken>());
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnknownCustomer_IsUnauthorized()
    {
        _customerLock.LockForCheckoutAsync(CustomerId, AddressId, Arg.Any<CancellationToken>()).Returns((CheckoutCustomer?)null);

        (await PlaceAsync()).Error.ShouldBe(CheckoutErrors.Unauthorized);
    }

    [Fact]
    public async Task ForeignAddress_IsAnAddressIdFieldError()
    {
        _customerLock.LockForCheckoutAsync(CustomerId, AddressId, Arg.Any<CancellationToken>()).Returns(Customer(withAddress: false));

        var result = await PlaceAsync();

        result.Error.FieldErrors!.Keys.ShouldBe(["addressId"]);
        await _cart.DidNotReceiveWithAnyArgs().PriceLockedCartAsync(default, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EmptyCart_IsNotAQCode_AndCarriesNoQuote()
    {
        _cart.PriceLockedCartAsync(CustomerId, Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(CheckoutPricing(Quote(empty: true)));

        var result = await PlaceAsync(useCredit: false);

        result.Error.ShouldBe(CheckoutErrors.CartEmpty);
        result.Error.Extensions.ShouldBeNull();
        await _cart.DidNotReceiveWithAnyArgs().QuoteAsync(default, default, default, Arg.Any<CancellationToken>());
        await _stock.DidNotReceiveWithAnyArgs().TryDecrementAsync(default, default!, Arg.Any<CancellationToken>());
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InsufficientStock_RollsBack_WithQuote()
    {
        _stock.TryDecrementAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyList<CatalogStockLine>>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await PlaceAsync();

        result.Error.Code.ShouldBe(CheckoutErrors.InsufficientStock.Code);
        result.Error.Extensions![CheckoutErrors.QuoteExtension].ShouldBeSameAs(_freshQuote);
        _orders.DidNotReceiveWithAnyArgs().Add(default!);
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LostLastRedemption_IsPromoLimitReached_WithQuote()
    {
        var promoCodeId = Guid.CreateVersion7();
        var quote = Quote(promo: new QuotePromoCode("ZEBDA10", QuotePromoCodeStatus.Applied, "تم"));
        _cart.PriceLockedCartAsync(CustomerId, "ZEBDA10", true, Arg.Any<CancellationToken>()).Returns(CheckoutPricing(quote, promoCodeId, 500));
        _redemptions.TryRedeemAsync(promoCodeId, CustomerId, Arg.Any<Guid>(), 500, Now, Arg.Any<CancellationToken>()).Returns(false);

        var result = await PlaceAsync("ZEBDA10");

        result.Error.Code.ShouldBe(CheckoutErrors.PromoLimitReached.Code);
        result.Error.Extensions!.ShouldContainKey(CheckoutErrors.QuoteExtension);
        _orders.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task OrderAlreadyPlacedWithTheKey_IsIdempotencyInProgress_BeforeTheCartIsRead()
    {
        _orders.ExistsForKeyAsync(CustomerId, "key-1", Arg.Any<CancellationToken>()).Returns(true);

        var result = await PlaceAsync();

        result.Error.ShouldBe(CheckoutErrors.IdempotencyInProgress);
        result.Error.Extensions.ShouldBeNull();
        Received.InOrder(() =>
        {
            _customerLock.LockForCheckoutAsync(CustomerId, AddressId, Arg.Any<CancellationToken>());
            _orders.ExistsForKeyAsync(CustomerId, "key-1", Arg.Any<CancellationToken>());
        });
        await _cart.DidNotReceiveWithAnyArgs().PriceLockedCartAsync(default, default, default, Arg.Any<CancellationToken>());
        await _stock.DidNotReceiveWithAnyArgs().TryDecrementAsync(default, default!, Arg.Any<CancellationToken>());
        _orders.DidNotReceiveWithAnyArgs().Add(default!);
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await _cart.DidNotReceiveWithAnyArgs().QuoteAsync(default, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BlockedCustomer_IsCheckedBeforeTheKeyLookup()
    {
        _customerLock.LockForCheckoutAsync(CustomerId, AddressId, Arg.Any<CancellationToken>()).Returns(Customer(CustomerAccountStatus.Blocked));
        _orders.ExistsForKeyAsync(CustomerId, "key-1", Arg.Any<CancellationToken>()).Returns(true);

        (await PlaceAsync()).Error.ShouldBe(CheckoutErrors.CustomerBlocked);
        await _orders.DidNotReceiveWithAnyArgs().ExistsForKeyAsync(default, default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IdempotencyKeyUniqueViolation_IsIdempotencyInProgress_WithoutQuote()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConstraintViolationException(ConstraintViolationKind.Unique, OrderingConstraints.CustomerIdempotencyKey, new InvalidOperationException()));

        var result = await PlaceAsync();

        result.Error.ShouldBe(CheckoutErrors.IdempotencyInProgress);
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await _cart.DidNotReceiveWithAnyArgs().QuoteAsync(default, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OtherConstraintViolations_Propagate()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConstraintViolationException(ConstraintViolationKind.Unique, "ux_orders_order_number", new InvalidOperationException()));

        await Should.ThrowAsync<ConstraintViolationException>(() => PlaceAsync());
    }

    [Fact]
    public void Check_RunsInTheDocumentedOrder()
    {
        var invalid = new QuotePromoCode("X", QuotePromoCodeStatus.Invalid, "x");

        PlaceOrderHandler.Check(Quote(empty: true, promo: invalid, meetsMinimum: false), codeSent: true, 0).ShouldBe(CheckoutErrors.CartEmpty);
        PlaceOrderHandler.Check(Quote(issue: new QuoteLineIssue("cart.item_out_of_stock", "x"), promo: invalid, meetsMinimum: false), true, 1)
            .ShouldBe(CheckoutErrors.CartHasIssues);
        PlaceOrderHandler.Check(Quote(promo: invalid, meetsMinimum: false), true, 1).ShouldBe(CheckoutErrors.PromoInvalid);
        PlaceOrderHandler.Check(Quote(promo: invalid, meetsMinimum: false), false, 1).ShouldBe(CheckoutErrors.BelowMinimumOrder);
        PlaceOrderHandler.Check(Quote(), false, Total + 1).ShouldBe(CheckoutErrors.PriceChanged);
        PlaceOrderHandler.Check(Quote(), false, Total).ShouldBeNull();
    }

    [Theory]
    [InlineData(QuotePromoCodeStatus.Invalid, "pricing.promo_invalid")]
    [InlineData(QuotePromoCodeStatus.NotApplicable, "pricing.promo_not_applicable")]
    [InlineData(QuotePromoCodeStatus.LimitReached, "pricing.promo_limit_reached")]
    [InlineData(QuotePromoCodeStatus.NotCombinable, "pricing.promo_not_combinable")]
    public async Task PromoStatus_MapsToItsCheckoutCode_WithQuote(QuotePromoCodeStatus status, string code)
    {
        var quote = Quote(promo: new QuotePromoCode("ZEBDA10", status, "x"));
        _cart.PriceLockedCartAsync(CustomerId, "ZEBDA10", true, Arg.Any<CancellationToken>()).Returns(CheckoutPricing(quote));

        var result = await PlaceAsync("ZEBDA10");

        result.Error.Code.ShouldBe(code);
        result.Error.Extensions!.ShouldContainKey(CheckoutErrors.QuoteExtension);
    }
}
