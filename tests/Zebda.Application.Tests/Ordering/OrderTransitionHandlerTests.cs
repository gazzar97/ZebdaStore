using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Abstractions;
using Zebda.Application.Ordering;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Application.Ordering.Admin;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Ordering.Orders;
using Zebda.Domain.Ordering;
using static Zebda.Application.Tests.Ordering.OrderingTestData;

namespace Zebda.Application.Tests.Ordering;

/// <summary>P4 AC 8–10: customer cancel and the admin transitions lock the order, write events, commit or do nothing.</summary>
public sealed class OrderTransitionHandlerTests
{
    private static readonly Guid CustomerId = Guid.CreateVersion7();
    private static readonly Guid AdminId = Guid.CreateVersion7();

    private readonly FakeTimeProvider _time = new(Now.AddHours(1));
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IOutbox _outbox = Substitute.For<IOutbox>();
    private readonly ICurrentActor _admin = Substitute.For<ICurrentActor>();
    private readonly Order _order = PlacedOrder(CustomerId);

    public OrderTransitionHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _orders.GetForUpdateAsync(_order.Id, Arg.Any<CancellationToken>()).Returns(_order);
        _order.ClearTransitions();
        _admin.Kind.Returns(ActorKind.Admin);
        _admin.Id.Returns(AdminId);
    }

    private CancelOrderHandler CustomerCancel() => new(_unitOfWork, _orders, _outbox, _time);

    private AdminChangeOrderStatusHandler ChangeStatus() => new(_unitOfWork, _orders, _outbox, _admin, _time);

    private AdminCancelOrderHandler AdminCancel() => new(_unitOfWork, _orders, _outbox, _admin, _time);

    private AdminReturnOrderHandler AdminReturn() => new(_unitOfWork, _orders, _outbox, _admin, _time);

    private Task<Domain.Common.Result> AdvanceAsync(OrderStatus to, string? reason = null) =>
        ChangeStatus().HandleAsync(new AdminChangeOrderStatusCommand(_order.Id, new AdminChangeOrderStatusRequest(to.ToString(), reason)), TestContext.Current.CancellationToken);

    [Fact]
    public async Task CustomerCancel_WritesHistoryAndEvents_AndCommits()
    {
        var result = await CustomerCancel().HandleAsync(new CancelOrderCommand(CustomerId, _order.Id, new CancelOrderRequest("غيرت رأيي")), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _order.Status.ShouldBe(OrderStatus.Cancelled);
        _order.CancellationReason.ShouldBe("غيرت رأيي");
        _order.Transitions.ShouldBeEmpty();
        _outbox.Received(1).Enqueue(Arg.Is<OrderStatusChanged>(e =>
            e.OrderId == _order.Id && e.From == OrderStatusKind.Pending && e.To == OrderStatusKind.Cancelled && e.Actor == OrderActorKind.Customer));
        _outbox.Received(1).Enqueue(Arg.Is<OrderCancelled>(e =>
            e.CancelledBy == OrderActorKind.Customer && e.Lines.Single().VariantId == VariantId && e.Lines.Single().Quantity == 2));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CustomerCancel_ForeignOrUnknownOrder_IsNotFound()
    {
        (await CustomerCancel().HandleAsync(new CancelOrderCommand(Guid.CreateVersion7(), _order.Id, new CancelOrderRequest("x")), TestContext.Current.CancellationToken))
            .Error.ShouldBe(OrderErrors.NotFound);
        (await CustomerCancel().HandleAsync(new CancelOrderCommand(CustomerId, Guid.CreateVersion7(), new CancelOrderRequest("x")), TestContext.Current.CancellationToken))
            .Error.ShouldBe(OrderErrors.NotFound);
        _order.Status.ShouldBe(OrderStatus.Pending);
    }

    [Fact]
    public async Task CustomerCancel_Twice_IsANoOp_AndLaterStatusesCannotBeCancelled()
    {
        var command = new CancelOrderCommand(CustomerId, _order.Id, new CancelOrderRequest("x"));
        (await CustomerCancel().HandleAsync(command, TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
        _outbox.ClearReceivedCalls();
        _unitOfWork.ClearReceivedCalls();

        (await CustomerCancel().HandleAsync(command, TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
        _outbox.DidNotReceiveWithAnyArgs().Enqueue(default!);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var preparing = PlacedOrder(CustomerId);
        preparing.ChangeStatusByAdmin(OrderStatus.Confirmed, AdminId, null, Now).IsSuccess.ShouldBeTrue();
        preparing.ChangeStatusByAdmin(OrderStatus.Preparing, AdminId, null, Now).IsSuccess.ShouldBeTrue();
        _orders.GetForUpdateAsync(preparing.Id, Arg.Any<CancellationToken>()).Returns(preparing);

        (await CustomerCancel().HandleAsync(new CancelOrderCommand(CustomerId, preparing.Id, new CancelOrderRequest("x")), TestContext.Current.CancellationToken))
            .Error.ShouldBe(OrderErrors.CannotCancel);
    }

    [Fact]
    public async Task AdminForwardSteps_PublishStatusChanged_AndDeliveredOnDelivery()
    {
        foreach (var to in new[] { OrderStatus.Confirmed, OrderStatus.Preparing, OrderStatus.OutForDelivery })
        {
            (await AdvanceAsync(to)).IsSuccess.ShouldBeTrue();
        }

        (await AdvanceAsync(OrderStatus.Delivered, "سلمت للبواب")).IsSuccess.ShouldBeTrue();

        _order.Status.ShouldBe(OrderStatus.Delivered);
        _order.DeliveredAt.ShouldBe(_time.GetUtcNow());
        _order.History.Last().ActorId.ShouldBe(AdminId);
        _order.History.Last().Reason.ShouldBe("سلمت للبواب");
        _outbox.Received(4).Enqueue(Arg.Any<OrderStatusChanged>());
        _outbox.Received(1).Enqueue(Arg.Is<OrderDelivered>(e => e.CustomerId == CustomerId && e.DeliveredAt == _time.GetUtcNow()));
        await _transaction.Received(4).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdminRepeat_IsANoOp_SkipIsInvalid_UnknownIsNotFound()
    {
        (await AdvanceAsync(OrderStatus.Confirmed)).IsSuccess.ShouldBeTrue();
        _outbox.ClearReceivedCalls();

        (await AdvanceAsync(OrderStatus.Confirmed)).IsSuccess.ShouldBeTrue();
        _outbox.DidNotReceiveWithAnyArgs().Enqueue(default!);

        (await AdvanceAsync(OrderStatus.Delivered)).Error.ShouldBe(OrderErrors.InvalidTransition);

        (await ChangeStatus().HandleAsync(
                new AdminChangeOrderStatusCommand(Guid.CreateVersion7(), new AdminChangeOrderStatusRequest("Confirmed")),
                TestContext.Current.CancellationToken))
            .Error.ShouldBe(OrderErrors.NotFound);
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdminCancel_ThenReturnIsInvalid_DeliveredCancelIsInvalid_ReturnRestores()
    {
        (await AdminCancel().HandleAsync(new AdminCancelOrderCommand(_order.Id, new AdminOrderReasonRequest("العميل لا يرد")), TestContext.Current.CancellationToken))
            .IsSuccess.ShouldBeTrue();
        _outbox.Received(1).Enqueue(Arg.Is<OrderCancelled>(e => e.CancelledBy == OrderActorKind.Admin));
        (await AdminReturn().HandleAsync(new AdminReturnOrderCommand(_order.Id, new AdminOrderReasonRequest("x")), TestContext.Current.CancellationToken))
            .Error.ShouldBe(OrderErrors.InvalidTransition);

        var delivered = PlacedOrder(CustomerId);
        foreach (var to in new[] { OrderStatus.Confirmed, OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Delivered })
        {
            delivered.ChangeStatusByAdmin(to, AdminId, null, Now).IsSuccess.ShouldBeTrue();
        }

        delivered.ClearTransitions();
        _orders.GetForUpdateAsync(delivered.Id, Arg.Any<CancellationToken>()).Returns(delivered);

        (await AdminCancel().HandleAsync(new AdminCancelOrderCommand(delivered.Id, new AdminOrderReasonRequest("x")), TestContext.Current.CancellationToken))
            .Error.ShouldBe(OrderErrors.InvalidTransition);
        (await AdminReturn().HandleAsync(new AdminReturnOrderCommand(delivered.Id, new AdminOrderReasonRequest("تالف")), TestContext.Current.CancellationToken))
            .IsSuccess.ShouldBeTrue();
        delivered.Status.ShouldBe(OrderStatus.Returned);
        _outbox.Received(1).Enqueue(Arg.Is<OrderReturned>(e => e.OrderId == delivered.Id && e.Lines.Single().Quantity == 2));
    }

    [Fact]
    public async Task AdminHandlers_RequireAnAdminActor()
    {
        _admin.Kind.Returns(ActorKind.Customer);

        await Should.ThrowAsync<InvalidOperationException>(() => AdvanceAsync(OrderStatus.Confirmed));
        await _unitOfWork.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
    }
}
