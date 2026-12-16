using Zebda.Domain.Ordering;

namespace Zebda.Domain.Tests.Ordering;

public class OrderStateMachineTests
{
    public static TheoryData<OrderStatus> AllStatuses() => new(Enum.GetValues<OrderStatus>());

    /// <summary>05 §6: (from, to) → who may trigger it; anything not listed is not allowed.</summary>
    private static readonly HashSet<(OrderStatus From, OrderStatus To, OrderActorType Actor)> Allowed =
    [
        (OrderStatus.Pending, OrderStatus.Confirmed, OrderActorType.Admin),
        (OrderStatus.Confirmed, OrderStatus.Preparing, OrderActorType.Admin),
        (OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderActorType.Admin),
        (OrderStatus.OutForDelivery, OrderStatus.Delivered, OrderActorType.Admin),
        (OrderStatus.Pending, OrderStatus.Cancelled, OrderActorType.Customer),
        (OrderStatus.Confirmed, OrderStatus.Cancelled, OrderActorType.Customer),
        (OrderStatus.Pending, OrderStatus.Cancelled, OrderActorType.Admin),
        (OrderStatus.Confirmed, OrderStatus.Cancelled, OrderActorType.Admin),
        (OrderStatus.Preparing, OrderStatus.Cancelled, OrderActorType.Admin),
        (OrderStatus.OutForDelivery, OrderStatus.Cancelled, OrderActorType.Admin),
        (OrderStatus.Delivered, OrderStatus.Returned, OrderActorType.Admin),
    ];

    [Fact]
    public void CanTransition_MatchesTheTableForEveryPairAndActor()
    {
        foreach (var from in Enum.GetValues<OrderStatus>())
        {
            foreach (var to in Enum.GetValues<OrderStatus>())
            {
                foreach (var actor in Enum.GetValues<OrderActorType>())
                {
                    OrderStateMachine.CanTransition(from, to, actor).ShouldBe(Allowed.Contains((from, to, actor)), $"{from} → {to} by {actor}");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void Helpers_AgreeWithTheTable(OrderStatus status)
    {
        OrderStateMachine.CanCustomerCancel(status).ShouldBe(Allowed.Contains((status, OrderStatus.Cancelled, OrderActorType.Customer)));
        OrderStateMachine.CanAdminCancel(status).ShouldBe(Allowed.Contains((status, OrderStatus.Cancelled, OrderActorType.Admin)));
        OrderStateMachine.CanReturn(status).ShouldBe(Allowed.Contains((status, OrderStatus.Returned, OrderActorType.Admin)));
        OrderStateMachine.NextAdminStatuses(status).ShouldBe(
            Enum.GetValues<OrderStatus>()
                .Where(to => to is not (OrderStatus.Cancelled or OrderStatus.Returned) && Allowed.Contains((status, to, OrderActorType.Admin)))
                .ToList());
        OrderStateMachine.IsOpen(status).ShouldBe(status is OrderStatus.Pending or OrderStatus.Confirmed or OrderStatus.Preparing or OrderStatus.OutForDelivery);
    }

    [Fact]
    public void ForwardTargets_AreTheFourAdminStatuses()
    {
        Enum.GetValues<OrderStatus>().Where(OrderStateMachine.IsForwardTarget).ShouldBe(
            [OrderStatus.Confirmed, OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Delivered]);
    }

    [Theory]
    [InlineData(OrderStatus.Pending, true, true, new[] { OrderStatus.Confirmed }, true, false)]
    [InlineData(OrderStatus.Pending, false, true, new OrderStatus[0], true, false)]
    [InlineData(OrderStatus.Pending, true, false, new[] { OrderStatus.Confirmed }, false, false)]
    [InlineData(OrderStatus.OutForDelivery, true, true, new[] { OrderStatus.Delivered }, true, false)]
    [InlineData(OrderStatus.Delivered, true, true, new OrderStatus[0], false, true)]
    [InlineData(OrderStatus.Delivered, true, false, new OrderStatus[0], false, false)]
    [InlineData(OrderStatus.Cancelled, true, true, new OrderStatus[0], false, false)]
    [InlineData(OrderStatus.Returned, true, true, new OrderStatus[0], false, false)]
    public void AvailableActions_CombineStateAndPermissions(
        OrderStatus status,
        bool canChangeStatus,
        bool canCancelOrReturn,
        OrderStatus[] next,
        bool cancel,
        bool @return)
    {
        var actions = OrderStateMachine.AvailableActions(status, canChangeStatus, canCancelOrReturn);

        actions.NextStatuses.ShouldBe(next);
        actions.CanCancel.ShouldBe(cancel);
        actions.CanReturn.ShouldBe(@return);
    }
}
