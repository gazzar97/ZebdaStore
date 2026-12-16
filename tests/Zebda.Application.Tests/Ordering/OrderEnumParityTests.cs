using Zebda.Application.Ordering;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Tests.Ordering;

/// <summary>
/// The integration-event enums are mapped from the domain enums by numeric cast (<see cref="OrderEvents"/>): both sides
/// must keep the same names in the same order, or an event would silently carry another status/actor.
/// </summary>
public sealed class OrderEnumParityTests
{
    [Fact]
    public void OrderStatusKind_MatchesOrderStatus_ByNameAndValue()
    {
        Enum.GetNames<OrderStatusKind>().ShouldBe(Enum.GetNames<OrderStatus>());
        foreach (var status in Enum.GetValues<OrderStatus>())
        {
            OrderEvents.ToKind(status).ToString().ShouldBe(status.ToString());
        }
    }

    [Fact]
    public void OrderActorKind_MatchesOrderActorType_ByNameAndValue()
    {
        Enum.GetNames<OrderActorKind>().ShouldBe(Enum.GetNames<OrderActorType>());
        foreach (var actor in Enum.GetValues<OrderActorType>())
        {
            OrderEvents.ToKind(actor).ToString().ShouldBe(actor.ToString());
        }
    }
}
