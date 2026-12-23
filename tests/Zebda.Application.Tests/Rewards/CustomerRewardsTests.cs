using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Application.Abstractions;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Application.Rewards.Contracts;
using Zebda.Application.Rewards.Customer;
using Zebda.Application.Rewards.Handlers;
using Zebda.Domain.Rewards;

namespace Zebda.Application.Tests.Rewards;

/// <summary>P5 A3b: labels, paging, the customer's queries and the restore handler. The SQL is tested in the integration tests.</summary>
public class CustomerRewardsTests
{
    private static readonly Guid CustomerId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);

    private readonly IRewardQueries _queries = Substitute.For<IRewardQueries>();
    private readonly IOrderReferences _orders = Substitute.For<IOrderReferences>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The table of the task spec, copied verbatim.</summary>
    [Theory]
    [InlineData(RewardEntryType.Earned, RewardEntryState.Pending, "مكافأة طلب جماعي")]
    [InlineData(RewardEntryType.Earned, RewardEntryState.Available, "مكافأة طلب جماعي")]
    [InlineData(RewardEntryType.Spent, RewardEntryState.Available, "استخدام رصيد في طلب")]
    [InlineData(RewardEntryType.SpendReversed, RewardEntryState.Available, "رجوع رصيد من طلب")]
    [InlineData(RewardEntryType.Reversed, RewardEntryState.Pending, "إلغاء مكافأة لم تُضف بعد")]
    [InlineData(RewardEntryType.Reversed, RewardEntryState.Available, "سحب مكافأة بعد إرجاع الطلب")]
    [InlineData(RewardEntryType.Expired, RewardEntryState.Available, "رصيد انتهت صلاحيته")]
    [InlineData(RewardEntryType.Adjustment, RewardEntryState.Available, "تعديل من خدمة العملاء")]
    public void Label_IsTheDocumentedText(RewardEntryType type, RewardEntryState state, string label) =>
        RewardLedgerLabels.For(type, state).ShouldBe(label);

    [Fact]
    public void EveryEntryType_HasALabel_AndAnUnknownOneThrows()
    {
        foreach (var type in Enum.GetValues<RewardEntryType>())
        {
            RewardLedgerLabels.For(type, RewardEntryState.Available).ShouldNotBeNullOrWhiteSpace();
        }

        Should.Throw<ArgumentOutOfRangeException>(() => RewardLedgerLabels.For((RewardEntryType)99, RewardEntryState.Available));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(int.MaxValue, 20)]
    public void Paging_AcceptsTheDocumentedRange(int page, int pageSize) =>
        new ListMyRewardLedgerQueryValidator().Validate(new ListMyRewardLedgerQuery(CustomerId, page, pageSize)).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(0, 20, "Page")]
    [InlineData(-1, 20, "Page")]
    [InlineData(1, 0, "PageSize")]
    [InlineData(1, 101, "PageSize")]
    public void Paging_RejectsEverythingElse(int page, int pageSize, string property) =>
        new ListMyRewardLedgerQueryValidator().Validate(new ListMyRewardLedgerQuery(CustomerId, page, pageSize))
            .Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(property);

    [Fact]
    public async Task Ledger_AsksForTheOrderNumbersOnce_AndOnlyForOrderRows()
    {
        var (first, unknown, reward) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        _queries.GetLedgerPageAsync(CustomerId, 2, 5, Ct).Returns(([
            Row(RewardEntryType.SpendReversed, 300, first, Now.AddDays(7)),
            Row(RewardEntryType.SpendReversed, 200, first, Now.AddDays(20)),
            Row(RewardEntryType.Spent, -500, first),
            Row(RewardEntryType.Spent, -10, unknown),
            Row(RewardEntryType.Earned, 1000, reward, Now.AddDays(90)),
        ], 10));
        _orders.GetAsync(default!, Ct).ReturnsForAnyArgs(new Dictionary<Guid, OrderReference> { [first] = new(first, "ZB-260001", "أحمد") });

        var page = await new ListMyRewardLedgerHandler(_queries, _orders).HandleAsync(new ListMyRewardLedgerQuery(CustomerId, 2, 5), Ct);

        (page.Page, page.PageSize, page.TotalCount).ShouldBe((2, 5, 10));
        page.Items.Select(i => i.OrderNumber).ShouldBe(["ZB-260001", "ZB-260001", "ZB-260001", null, null]);
        page.Items.Select(i => i.Amount).ShouldBe([300, 200, -500, -10, 1000]);
        page.Items[0].ExpiresAt.ShouldBe(Now.AddDays(7).UtcDateTime);
        page.Items[2].ExpiresAt.ShouldBeNull();
        _orders.ReceivedCalls().Count().ShouldBe(1);
        await _orders.Received(1).GetAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(first) && ids.Contains(unknown)), Ct);
    }

    [Fact]
    public async Task Ledger_WithoutOrderRows_DoesNotAskOrdering()
    {
        _queries.GetLedgerPageAsync(CustomerId, 1, 20, Ct).Returns(([Row(RewardEntryType.Expired, -5, Guid.CreateVersion7())], 1));

        var page = await new ListMyRewardLedgerHandler(_queries, _orders).HandleAsync(new ListMyRewardLedgerQuery(CustomerId), Ct);

        page.Items.ShouldHaveSingleItem().OrderNumber.ShouldBeNull();
        _orders.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Rewards_AsksForFourteenDaysAndFiveDates()
    {
        var credit = Substitute.For<IRewardCreditReader>();
        credit.GetBalanceAsync(CustomerId, Ct).Returns(new RewardBalance(1500, 2000));
        _queries.GetExpiringAsync(CustomerId, Now, Now.AddDays(14), 5, Ct).Returns([new ExpiringCreditRow(500, Now.AddDays(3))]);

        var response = await new GetMyRewardsHandler(credit, _queries, new FakeTimeProvider(Now)).HandleAsync(new GetMyRewardsQuery(CustomerId), Ct);

        (response.Available, response.Pending).ShouldBe((1500, 2000));
        response.ExpiringSoon.ShouldBe([new ExpiringCredit(500, Now.AddDays(3).UtcDateTime)]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelledAndReturnedOrders_RestoreTheirCredit_InTheirOwnTransaction(bool cancelled)
    {
        var orderId = Guid.CreateVersion7();
        var (unitOfWork, transaction, ledger) = (Substitute.For<IUnitOfWork>(), Substitute.For<IUnitOfWorkTransaction>(), Substitute.For<IRewardLedger>());
        unitOfWork.BeginTransactionAsync(Ct).Returns(transaction);

        await RestoreAsync(new OrderCreditRestoreHandler(unitOfWork, ledger), orderId, cancelled);

        Received.InOrder(() =>
        {
            unitOfWork.BeginTransactionAsync(Ct);
            ledger.RestoreSpendAsync(CustomerId, orderId, Ct);
            transaction.CommitAsync(Ct);
            transaction.DisposeAsync();
        });
    }

    [Fact]
    public async Task AFailedRestore_IsNotCommitted_SoTheOutboxRetries()
    {
        var (unitOfWork, transaction, ledger) = (Substitute.For<IUnitOfWork>(), Substitute.For<IUnitOfWorkTransaction>(), Substitute.For<IRewardLedger>());
        unitOfWork.BeginTransactionAsync(Ct).Returns(transaction);
        ledger.RestoreSpendAsync(default, default, Ct).ThrowsAsyncForAnyArgs(new InvalidOperationException("x"));

        await Should.ThrowAsync<InvalidOperationException>(() => RestoreAsync(new OrderCreditRestoreHandler(unitOfWork, ledger), Guid.CreateVersion7(), cancelled: true));

        await transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await transaction.Received(1).DisposeAsync();
    }

    private static Task RestoreAsync(OrderCreditRestoreHandler handler, Guid orderId, bool cancelled) =>
        cancelled
            ? handler.HandleAsync(new OrderCancelled(orderId, CustomerId, [], OrderActorKind.Customer, Now), Ct)
            : handler.HandleAsync(new OrderReturned(orderId, CustomerId, [], Now), Ct);

    private static RewardLedgerRow Row(RewardEntryType type, long amount, Guid sourceId, DateTimeOffset? expiresAt = null) =>
        new(Guid.CreateVersion7(), type, RewardEntryState.Available, amount, sourceId, expiresAt, Now);
}
