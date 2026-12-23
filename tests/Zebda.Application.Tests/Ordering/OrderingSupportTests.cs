using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Application.Abstractions;
using Zebda.Application.Cart;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Catalog.Handlers;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Identity.Handlers;
using Zebda.Application.Identity.Profile;
using Zebda.Application.Ordering;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Ordering.Handlers;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Pricing.Handlers;
using Zebda.Application.Pricing.Quotes;
using Zebda.Application.Rewards.Contracts;
using Zebda.Application.Tests.Cart;
using Zebda.Domain.Catalog;
using Zebda.Domain.Identity;
using Zebda.Domain.Pricing;
using CustomerCart = Zebda.Domain.Cart.Cart;
using OrderStockLine = Zebda.Application.Ordering.Contracts.OrderStockLine;

namespace Zebda.Application.Tests.Ordering;

/// <summary>The cross-module handlers and helpers of P4 Part A (AC 10–13, PII masking, deletion lock order).</summary>
public sealed class OrderingSupportTests
{
    private static readonly DateTimeOffset Now = OrderingTestData.Now;

    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();

    public OrderingSupportTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
    }

    [Fact]
    public async Task StockRestore_AddsBackPerVariantAscending_AndCommits()
    {
        var ledger = Substitute.For<IStockLedger>();
        ledger.TryApplyAsync(default, default, default, default, default, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(c =>
            StockMovement.ForAdjustment(c.ArgAt<Guid>(0), c.ArgAt<int>(1), StockMovementReason.Restock, null, Guid.CreateVersion7(), 10, Now));
        var orderId = Guid.CreateVersion7();
        var low = new Guid("00000000-0000-7000-8000-000000000001");
        var high = new Guid("00000000-0000-7000-8000-000000000002");
        var handler = new OrderStockRestoreHandler(_unitOfWork, ledger);

        await handler.HandleAsync(
            new OrderCancelled(orderId, Guid.CreateVersion7(), [new OrderStockLine(high, 1), new OrderStockLine(low, 2), new OrderStockLine(high, 3)], OrderActorKind.Admin, Now),
            TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            ledger.TryApplyAsync(low, 2, StockMovementReason.OrderCancelled, null, orderId, null, Arg.Any<CancellationToken>());
            ledger.TryApplyAsync(high, 4, StockMovementReason.OrderCancelled, null, orderId, null, Arg.Any<CancellationToken>());
            _transaction.CommitAsync(Arg.Any<CancellationToken>());
        });

        await handler.HandleAsync(new OrderReturned(orderId, Guid.CreateVersion7(), [new OrderStockLine(low, 1)], Now), TestContext.Current.CancellationToken);
        await ledger.Received(1).TryApplyAsync(low, 1, StockMovementReason.OrderReturned, null, orderId, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StockRestore_AlreadyRestored_RollsBackQuietly_AndAMissingVariantThrows()
    {
        var ledger = Substitute.For<IStockLedger>();
        ledger.TryApplyAsync(default, default, default, default, default, default, Arg.Any<CancellationToken>()).ThrowsAsyncForAnyArgs(
            new ConstraintViolationException(ConstraintViolationKind.Unique, OrderStockRestoreHandler.OrderMovementConstraint, new InvalidOperationException()));
        var handler = new OrderStockRestoreHandler(_unitOfWork, ledger);
        var line = new OrderStockLine(Guid.CreateVersion7(), 1);

        await handler.HandleAsync(new OrderReturned(Guid.CreateVersion7(), Guid.CreateVersion7(), [line], Now), TestContext.Current.CancellationToken);
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());

        ledger.TryApplyAsync(default, default, default, default, default, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs((StockMovement?)null);
        await Should.ThrowAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new OrderReturned(Guid.CreateVersion7(), Guid.CreateVersion7(), [line], Now), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task PromoReversal_CommitsOnlyWhenARedemptionWasReversed()
    {
        var writer = Substitute.For<IPromoRedemptionWriter>();
        var orderId = Guid.CreateVersion7();
        var handler = new PromoRedemptionReversalHandler(_unitOfWork, writer);

        writer.ReverseForOrderAsync(orderId, Arg.Any<CancellationToken>()).Returns(0);
        await handler.HandleAsync(new OrderCancelled(orderId, Guid.CreateVersion7(), [], OrderActorKind.Customer, Now), TestContext.Current.CancellationToken);
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());

        writer.ReverseForOrderAsync(orderId, Arg.Any<CancellationToken>()).Returns(1);
        await handler.HandleAsync(new OrderReturned(orderId, Guid.CreateVersion7(), [], Now), TestContext.Current.CancellationToken);
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FirstDelivery_IsRecordedOnTheCustomer()
    {
        var customers = Substitute.For<ICustomerRepository>();
        var customerId = Guid.CreateVersion7();

        await new FirstDeliveredOrderHandler(customers).HandleAsync(new OrderDelivered(Guid.CreateVersion7(), customerId, Now), TestContext.Current.CancellationToken);

        await customers.Received(1).SetFirstDeliveredOrderAtAsync(customerId, Now, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Anonymization_RewritesTheSnapshots_WithTheContractValues()
    {
        var orders = Substitute.For<IOrderRepository>();
        var customerId = Guid.CreateVersion7();

        await new OrderingAnonymizationHandler(orders).HandleAsync(new CustomerAnonymized(customerId), TestContext.Current.CancellationToken);

        await orders.Received(1).AnonymizeCustomerAsync(customerId, "عميل محذوف", Customer.Tombstone(customerId), Arg.Any<CancellationToken>());
        CustomerAnonymized.DeletedName.ShouldBe(Zebda.Domain.Ordering.Order.DeletedCustomerName);
    }

    [Fact]
    public async Task DeletionBlocker_AsksForOpenOrders()
    {
        var orders = Substitute.For<IOrderRepository>();
        var customerId = Guid.CreateVersion7();
        orders.HasOpenOrderAsync(customerId, Arg.Any<CancellationToken>()).Returns(true);

        (await new OrderDeletionBlocker(orders).IsBlockingAsync(customerId, TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await new OrderDeletionBlocker(orders).IsBlockingAsync(Guid.CreateVersion7(), TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteMe_LocksTheCustomerBeforeAskingTheBlockers()
    {
        var time = new FakeTimeProvider(Now);
        var customers = Substitute.For<ICustomerRepository>();
        var tokens = Substitute.For<IRefreshTokenRepository>();
        var blocker = Substitute.For<IAccountDeletionBlocker>();
        var customer = Customer.Register(PhoneNumber.Parse("01001234567").Value, SignupChannel.App, Now);
        customers.GetWithDevicesForUpdateAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        var handler = new DeleteMeHandler(customers, tokens, [blocker], _unitOfWork, time);

        blocker.IsBlockingAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(true);
        (await handler.HandleAsync(new DeleteMeCommand(customer.Id), TestContext.Current.CancellationToken)).Error.ShouldBe(IdentityErrors.DeletionBlocked);
        Received.InOrder(() =>
        {
            _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>());
            customers.GetWithDevicesForUpdateAsync(customer.Id, Arg.Any<CancellationToken>());
            blocker.IsBlockingAsync(customer.Id, Arg.Any<CancellationToken>());
        });
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());

        blocker.IsBlockingAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(false);
        (await handler.HandleAsync(new DeleteMeCommand(customer.Id), TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
        customer.Status.ShouldBe(CustomerStatus.PendingDeletion);
        await tokens.Received(1).RevokeAllAsync(customer.Id, Now, Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());

        (await handler.HandleAsync(new DeleteMeCommand(Guid.CreateVersion7()), TestContext.Current.CancellationToken)).Error.ShouldBe(IdentityErrors.NotFound);
    }

    [Theory]
    [InlineData("+201001234567", "+20 100 ••• 4567")]
    [InlineData("deleted:0195", "deleted:0195")]
    [InlineData("garbage", PiiMasking.UnknownMaskedPhone)]
    public void Mask_FollowsTheOtpFormat_KeepsTombstones(string phone, string expected) => PiiMasking.Mask(phone).ShouldBe(expected);

    [Fact]
    public void Masking_DependsOnCustomersPii()
    {
        var actor = Substitute.For<ICurrentActor>();
        var masking = new PiiMasking(actor);

        masking.CanSeePii.ShouldBeFalse();
        masking.Phone("+201001234567").ShouldBe("+20 100 ••• 4567");
        masking.Email("a@b.c").ShouldBeNull();

        actor.HasPermission(Permissions.CustomersPii).Returns(true);
        masking.CanSeePii.ShouldBeTrue();
        masking.Phone("+201001234567").ShouldBe("+201001234567");
        masking.Email("a@b.c").ShouldBe("a@b.c");
    }

    [Theory]
    [InlineData("01001234567", "+201001234567")]
    [InlineData("+20 100 123 4567", "+201001234567")]
    [InlineData("ZB-260001", null)]
    [InlineData("أحمد", null)]
    public void TryNormalizePhone_AcceptsEveryPhoneFormat(string value, string? expected) => PiiMasking.TryNormalizePhone(value).ShouldBe(expected);

    [Fact]
    public void AddressMapping_UsesIntegerMicrodegrees()
    {
        var snapshot = OrderAddressMapping.ToSnapshot(OrderingTestData.Address());

        snapshot.LatitudeMicrodegrees.ShouldBe(30_056_100);
        snapshot.LongitudeMicrodegrees.ShouldBe(31_330_100);
        OrderAddressMapping.ToDegrees(snapshot.LatitudeMicrodegrees).ShouldBe(30.0561m);
        OrderAddressMapping.ToDegrees(null).ShouldBeNull();
        OrderAddressMapping.ToMicrodegrees(null).ShouldBeNull();
        OrderAddressMapping.ToMicrodegrees(-0.0000004m).ShouldBe(0);
    }

    [Fact]
    public async Task CartCheckout_PricesTheLockedCart_KeepsOnlyCleanLines_AndClears()
    {
        var time = new FakeTimeProvider(Now);
        var carts = Substitute.For<ICartRepository>();
        var catalog = Substitute.For<ICatalogVariantReader>();
        var calculator = Substitute.For<ICartQuoteCalculator>();
        var customerId = Guid.CreateVersion7();
        var good = CartHandlerTests.Snapshot(stock: 10, price: 3500, sale: 3200);
        var gone = CartHandlerTests.Snapshot(orderable: false);
        var cart = CustomerCart.Create(customerId, Now);
        cart.SetQuantity(good.VariantId, 2, Now).IsSuccess.ShouldBeTrue();
        cart.SetQuantity(gone.VariantId, 1, Now.AddSeconds(1)).IsSuccess.ShouldBeTrue();
        carts.GetForUpdateAsync(customerId, Arg.Any<CancellationToken>()).Returns(cart);
        catalog.GetSnapshotsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([good, gone]);
        var quote = OrderingTestData.Quote();
        var promoCodeId = Guid.CreateVersion7();
        calculator.PriceAsync(Arg.Any<CartQuoteInput>(), Arg.Any<CancellationToken>())
            .Returns(new PricedQuote(quote, new Dictionary<int, long> { [0] = 640 }, promoCodeId, 300));
        var checkout = new CartCheckout(carts, new CartPricer(catalog, calculator, time, NullLogger<CartPricer>.Instance), time);

        var pricing = await checkout.PriceLockedCartAsync(customerId, "ZEBDA10", true, TestContext.Current.CancellationToken);

        var line = pricing.Lines.ShouldHaveSingleItem();
        line.VariantId.ShouldBe(good.VariantId);
        line.Sku.ShouldBe("SKU-1");
        line.LineSubtotal.ShouldBe(6400);
        line.LineDiscount.ShouldBe(640);
        pricing.AppliedPromoCodeId.ShouldBe(promoCodeId);
        pricing.PromoCodeAmount.ShouldBe(300);
        await calculator.Received(1).PriceAsync(
            Arg.Is<CartQuoteInput>(i => i.PromoCode == "ZEBDA10" && i.Lines.Count == 2 && i.Lines[1].Availability == LineAvailability.Unavailable),
            Arg.Any<CancellationToken>());

        await checkout.ClearAsync(customerId, TestContext.Current.CancellationToken);
        cart.Items.ShouldBeEmpty();

        carts.GetForUpdateAsync(customerId, Arg.Any<CancellationToken>()).Returns((CustomerCart?)null);
        (await checkout.PriceLockedCartAsync(customerId, null, true, TestContext.Current.CancellationToken)).Lines.ShouldBeEmpty();
        await checkout.ClearAsync(customerId, TestContext.Current.CancellationToken);

        carts.GetItemsAsync(customerId, Arg.Any<CancellationToken>()).Returns([]);
        (await checkout.QuoteAsync(customerId, null, false, TestContext.Current.CancellationToken)).ShouldBeSameAs(quote);
    }

    /// <summary>P5 B2b AC 6: the real calculator, with a line before the others that is not priced.</summary>
    [Fact]
    public async Task CartCheckout_GivesEveryLineItsOwnDiscount()
    {
        var time = new FakeTimeProvider(Now);
        var carts = Substitute.For<ICartRepository>();
        var catalog = Substitute.For<ICatalogVariantReader>();
        var promotions = Substitute.For<IPromotionReader>();
        var codes = Substitute.For<IPromoCodeReader>();
        var settings = Substitute.For<IAppSettings>();
        var customerId = Guid.CreateVersion7();
        CatalogVariantSnapshot[] snapshots =
        [
            CartHandlerTests.Snapshot(orderable: false),
            CartHandlerTests.Snapshot(price: 3_333),
            CartHandlerTests.Snapshot(price: 10_000, sale: 9_000),
            CartHandlerTests.Snapshot(price: 7_777),
        ];
        var cart = CustomerCart.Create(customerId, Now);
        foreach (var (index, quantity) in new[] { (0, 1), (1, 2), (2, 3), (3, 1) })
        {
            cart.SetQuantity(snapshots[index].VariantId, quantity, Now.AddSeconds(index)).IsSuccess.ShouldBeTrue();
        }

        carts.GetForUpdateAsync(customerId, Arg.Any<CancellationToken>()).Returns(cart);
        catalog.GetSnapshotsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(snapshots);
        promotions.GetLiveAsync(Now, Arg.Any<CancellationToken>()).Returns(
            [new PromotionRule(Guid.CreateVersion7(), "عرض", PromotionScope.Product, [snapshots[2].ProductId, snapshots[3].ProductId], DiscountType.Percent, 1000, null, null, 1, true)]);
        var code = new PromoCodeRule(Guid.CreateVersion7(), "ZEBDA10", DiscountType.Percent, 1000, null, null, true);
        codes.FindAsync("ZEBDA10", Arg.Any<CancellationToken>()).Returns(new PromoCodeSnapshot(code, MarketingStatus.Active, Now.AddDays(-1), null, null, 1, 0, false));
        settings.GetDeliveryAsync(Arg.Any<CancellationToken>()).Returns(DeliverySettings.Default);
        settings.GetDiscountCapAsync(Arg.Any<CancellationToken>()).Returns(DiscountCapSettings.Default);
        var calculator = new CartQuoteCalculator(promotions, codes, Substitute.For<ICustomerOrderHistory>(), settings, Substitute.For<IRewardCreditReader>(), time);
        var checkout = new CartCheckout(carts, new CartPricer(catalog, calculator, time, NullLogger<CartPricer>.Instance), time);

        var pricing = await checkout.PriceLockedCartAsync(customerId, "ZEBDA10", false, TestContext.Current.CancellationToken);

        pricing.Lines.Select(l => (l.VariantId, l.LineDiscount))
            .ShouldBe([(snapshots[1].VariantId, 667L), (snapshots[2].VariantId, 5_130L), (snapshots[3].VariantId, 1_478L)]);
        pricing.Quote.DiscountTotal.ShouldBe(7_275);
        pricing.PromoCodeAmount.ShouldBe(3_797);
    }
}
