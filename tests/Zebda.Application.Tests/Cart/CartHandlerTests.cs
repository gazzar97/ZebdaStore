using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Abstractions;
using Zebda.Application.Cart;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Cart;
using CustomerCart = Zebda.Domain.Cart.Cart;

namespace Zebda.Application.Tests.Cart;

public sealed class CartHandlerTests
{
    private static readonly Guid CustomerId = Guid.CreateVersion7();

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero));
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly ICartRepository _carts = Substitute.For<ICartRepository>();
    private readonly ICatalogVariantReader _catalog = Substitute.For<ICatalogVariantReader>();

    public CartHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
    }

    internal static CatalogVariantSnapshot Snapshot(
        Guid? variantId = null,
        int stock = 10,
        int? maxPerOrder = null,
        bool orderable = true,
        CatalogStockStatus status = CatalogStockStatus.Available,
        long price = 1000,
        long? sale = null) =>
        new(variantId ?? Guid.CreateVersion7(), Guid.CreateVersion7(), "منتج", "عبوة", "SKU-1", null, null, price, sale, stock, status, maxPerOrder, orderable, [Guid.CreateVersion7()]);

    private SetCartItemHandler SetHandler() => new(_unitOfWork, _carts, _catalog, _time);

    private CustomerCart GivenCart(params (Guid VariantId, int Quantity)[] lines)
    {
        var cart = CustomerCart.Create(CustomerId, _time.GetUtcNow());
        foreach (var (variantId, quantity) in lines)
        {
            cart.SetQuantity(variantId, quantity, _time.GetUtcNow()).IsSuccess.ShouldBeTrue();
        }

        _carts.GetForUpdateAsync(CustomerId, Arg.Any<CancellationToken>()).Returns(cart);
        return cart;
    }

    private void GivenSnapshot(CatalogVariantSnapshot snapshot) =>
        _catalog.GetSnapshotsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([snapshot]);

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public async Task SetItem_QuantityOutOfRange_IsAFieldError(int quantity)
    {
        var result = await SetHandler().HandleAsync(new SetCartItemCommand(CustomerId, Guid.CreateVersion7(), quantity), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(CartErrors.QuantityOutOfRange);
        await _unitOfWork.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetItem_UnknownVariant_IsNotFound()
    {
        _catalog.GetSnapshotsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await SetHandler().HandleAsync(new SetCartItemCommand(CustomerId, Guid.CreateVersion7(), 1), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(CartErrors.NotFound);
    }

    [Fact]
    public async Task SetItem_NewLine_CreatesTheCartAndCommits()
    {
        var snapshot = Snapshot();
        GivenSnapshot(snapshot);
        var cart = GivenCart();

        var result = await SetHandler().HandleAsync(new SetCartItemCommand(CustomerId, snapshot.VariantId, 3), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        cart.Find(snapshot.VariantId)!.Quantity.ShouldBe(3);
        await _carts.Received(1).CreateIfMissingAsync(CustomerId, _time.GetUtcNow(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetItem_MissingCartAfterCreate_Throws()
    {
        var snapshot = Snapshot();
        GivenSnapshot(snapshot);
        _carts.GetForUpdateAsync(CustomerId, Arg.Any<CancellationToken>()).Returns((CustomerCart?)null);

        await Should.ThrowAsync<InvalidOperationException>(() => SetHandler().HandleAsync(new SetCartItemCommand(CustomerId, snapshot.VariantId, 1), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SetItem_IncreaseBeyondStock_IsOutOfStock()
    {
        var snapshot = Snapshot(stock: 5);
        GivenSnapshot(snapshot);
        var cart = GivenCart((snapshot.VariantId, 4));

        var result = await SetHandler().HandleAsync(new SetCartItemCommand(CustomerId, snapshot.VariantId, 6), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(CartErrors.ItemOutOfStock);
        cart.Find(snapshot.VariantId)!.Quantity.ShouldBe(4);
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetItem_DecreaseOfAnUnavailableLine_AlwaysSucceeds()
    {
        var snapshot = Snapshot(stock: 0, orderable: false, maxPerOrder: 1);
        GivenSnapshot(snapshot);
        var cart = GivenCart((snapshot.VariantId, 8));

        var result = await SetHandler().HandleAsync(new SetCartItemCommand(CustomerId, snapshot.VariantId, 2), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        cart.Find(snapshot.VariantId)!.Quantity.ShouldBe(2);
    }

    [Fact]
    public async Task SetItem_SameQuantity_SkipsTheChecks()
    {
        var snapshot = Snapshot(stock: 0, orderable: false);
        GivenSnapshot(snapshot);
        GivenCart((snapshot.VariantId, 3));

        var result = await SetHandler().HandleAsync(new SetCartItemCommand(CustomerId, snapshot.VariantId, 3), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task SetItem_FiftyFirstLine_IsLineLimitReached()
    {
        var snapshot = Snapshot();
        GivenSnapshot(snapshot);
        GivenCart(Enumerable.Range(0, CustomerCart.MaxLines).Select(_ => (Guid.CreateVersion7(), 1)).ToArray());

        var result = await SetHandler().HandleAsync(new SetCartItemCommand(CustomerId, snapshot.VariantId, 1), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(CartErrors.LineLimitReached);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void CheckIncrease_FollowsTheOrderUnavailableMaxPerOrderStock()
    {
        SetCartItemHandler.CheckIncrease(9, Snapshot(stock: 1, maxPerOrder: 2, orderable: false)).ShouldBe(CartErrors.ItemUnavailable);
        SetCartItemHandler.CheckIncrease(9, Snapshot(stock: 1, maxPerOrder: 2)).ShouldBe(CartErrors.MaxPerOrderExceeded);
        SetCartItemHandler.CheckIncrease(2, Snapshot(stock: 1, maxPerOrder: 2)).ShouldBe(CartErrors.ItemOutOfStock);
        SetCartItemHandler.CheckIncrease(2, Snapshot(stock: 2, maxPerOrder: 2)).ShouldBeNull();
        SetCartItemHandler.CheckIncrease(2, Snapshot(stock: 2)).ShouldBeNull();
    }

    [Fact]
    public async Task Remove_ExistingLine_SavesAndCommits()
    {
        var variantId = Guid.CreateVersion7();
        var cart = GivenCart((variantId, 1));

        var result = await new RemoveCartItemHandler(_unitOfWork, _carts, _time).HandleAsync(new RemoveCartItemCommand(CustomerId, variantId), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        cart.Items.ShouldBeEmpty();
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remove_MissingCartOrLine_IsANoOp()
    {
        var handler = new RemoveCartItemHandler(_unitOfWork, _carts, _time);
        _carts.GetForUpdateAsync(CustomerId, Arg.Any<CancellationToken>()).Returns((CustomerCart?)null);
        (await handler.HandleAsync(new RemoveCartItemCommand(CustomerId, Guid.CreateVersion7()), TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();

        GivenCart();
        (await handler.HandleAsync(new RemoveCartItemCommand(CustomerId, Guid.CreateVersion7()), TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Clear_RemovesEveryLine_AndAnEmptyCartIsANoOp()
    {
        var handler = new ClearCartHandler(_unitOfWork, _carts, _time);
        var cart = GivenCart((Guid.CreateVersion7(), 1), (Guid.CreateVersion7(), 2));

        (await handler.HandleAsync(new ClearCartCommand(CustomerId), TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
        cart.Items.ShouldBeEmpty();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        (await handler.HandleAsync(new ClearCartCommand(CustomerId), TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
        _carts.GetForUpdateAsync(CustomerId, Arg.Any<CancellationToken>()).Returns((CustomerCart?)null);
        (await handler.HandleAsync(new ClearCartCommand(CustomerId), TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Quote_BuildsLinesInCartOrder_SkipsUnknownVariants_AndPassesTheCode()
    {
        var calculator = Substitute.For<ICartQuoteCalculator>();
        CartQuoteInput? captured = null;
        calculator.PriceAsync(Arg.Do<CartQuoteInput>(i => captured = i), Arg.Any<CancellationToken>())
            .Returns(new PricedQuote(null!, new Dictionary<Guid, long>(), null, 0));
        var first = Snapshot(stock: 1);
        var unknown = Guid.CreateVersion7();
        var third = Snapshot(orderable: false);
        _carts.GetItemsAsync(CustomerId, Arg.Any<CancellationToken>()).Returns(
        [
            new CartLineRow(first.VariantId, 2, _time.GetUtcNow()),
            new CartLineRow(unknown, 1, _time.GetUtcNow()),
            new CartLineRow(third.VariantId, 1, _time.GetUtcNow()),
        ]);
        _catalog.GetSnapshotsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([third, first]);

        var handler = new QuoteCartHandler(_carts, new CartPricer(_catalog, calculator, _time, NullLogger<CartPricer>.Instance));
        await handler.HandleAsync(new QuoteCartQuery(CustomerId, "  ", UseCredit: false), TestContext.Current.CancellationToken);

        captured.ShouldNotBeNull();
        captured.PromoCode.ShouldBeNull();
        captured.UseCredit.ShouldBeFalse();
        captured.Lines.Select(l => l.VariantId).ShouldBe([first.VariantId, third.VariantId]);
        captured.Lines.Select(l => l.Position).ShouldBe([0, 1]);
        captured.Lines[0].Availability.ShouldBe(LineAvailability.InsufficientStock);
        captured.Lines[1].Availability.ShouldBe(LineAvailability.Unavailable);
    }

    [Fact]
    public async Task Quote_EmptyCart_DoesNotReadTheCatalog()
    {
        var calculator = Substitute.For<ICartQuoteCalculator>();
        calculator.PriceAsync(Arg.Any<CartQuoteInput>(), Arg.Any<CancellationToken>()).Returns(new PricedQuote(null!, new Dictionary<Guid, long>(), null, 0));
        _carts.GetItemsAsync(CustomerId, Arg.Any<CancellationToken>()).Returns([]);

        var handler = new QuoteCartHandler(_carts, new CartPricer(_catalog, calculator, _time, NullLogger<CartPricer>.Instance));
        await handler.HandleAsync(new QuoteCartQuery(CustomerId, "save10"), TestContext.Current.CancellationToken);

        await _catalog.DidNotReceive().GetSnapshotsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await calculator.Received(1).PriceAsync(Arg.Is<CartQuoteInput>(i => i.Lines.Count == 0 && i.PromoCode == "save10" && i.UseCredit), Arg.Any<CancellationToken>());
    }
}
