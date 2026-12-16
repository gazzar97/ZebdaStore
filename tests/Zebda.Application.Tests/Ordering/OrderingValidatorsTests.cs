using Zebda.Application.Ordering;

namespace Zebda.Application.Tests.Ordering;

/// <summary>06 §2.5 / §3.3 field rules (camelCase keys).</summary>
public sealed class OrderingValidatorsTests
{
    private static string[] Keys<T>(FluentValidation.IValidator<T> validator, T value) =>
        validator.Validate(value).Errors.Select(e => char.ToLowerInvariant(e.PropertyName[0]) + e.PropertyName[1..]).Distinct().ToArray();

    [Fact]
    public void PlaceOrder_RequiresAddressAndExpectedTotal_AndLimitsCodeAndNotes()
    {
        var validator = new PlaceOrderRequestValidator();

        Keys(validator, new PlaceOrderRequest(Guid.NewGuid(), "ZEBDA10", true, "  ok  ", 0)).ShouldBeEmpty();
        Keys(validator, new PlaceOrderRequest(Guid.NewGuid(), null, null, new string(' ', 400), 10)).ShouldBeEmpty();
        Keys(validator, new PlaceOrderRequest(null, new string('A', 41), null, new string('x', 301), null))
            .ShouldBe(["addressId", "promoCode", "notes", "expectedTotal"], ignoreOrder: true);
        Keys(validator, new PlaceOrderRequest(Guid.NewGuid(), null, null, null, -1)).ShouldBe(["expectedTotal"]);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("   ", false)]
    [InlineData(" سبب ", true)]
    public void Reasons_AreRequiredAndTrimmed(string? reason, bool valid)
    {
        new CancelOrderRequestValidator().Validate(new CancelOrderRequest(reason)).IsValid.ShouldBe(valid);
        new AdminOrderReasonRequestValidator().Validate(new AdminOrderReasonRequest(reason)).IsValid.ShouldBe(valid);
    }

    [Fact]
    public void Reasons_AreAtMost300()
    {
        new CancelOrderRequestValidator().Validate(new CancelOrderRequest(new string('x', 300))).IsValid.ShouldBeTrue();
        Keys(new AdminOrderReasonRequestValidator(), new AdminOrderReasonRequest(new string('x', 301))).ShouldBe(["reason"]);
    }

    [Theory]
    [InlineData("Confirmed", true)]
    [InlineData("preparing", true)]
    [InlineData("OutForDelivery", true)]
    [InlineData("Delivered", true)]
    [InlineData("Pending", false)]
    [InlineData("Cancelled", false)]
    [InlineData("Returned", false)]
    [InlineData("1", false)]
    [InlineData("Shipped", false)]
    [InlineData(null, false)]
    public void ChangeStatus_AcceptsOnlyForwardTargets(string? toStatus, bool valid) =>
        new AdminChangeOrderStatusRequestValidator().Validate(new AdminChangeOrderStatusRequest(toStatus)).IsValid.ShouldBe(valid);

    [Fact]
    public void ChangeStatus_ReasonIsOptional_UpTo300() =>
        Keys(new AdminChangeOrderStatusRequestValidator(), new AdminChangeOrderStatusRequest("Confirmed", new string('x', 301))).ShouldBe(["reason"]);

    [Fact]
    public void Lists_ValidateStatusRangeQueryAndPaging()
    {
        Keys(new ListOrdersQueryValidator(), new ListOrdersQuery(Guid.NewGuid(), "Delivered")).ShouldBeEmpty();
        Keys(new ListOrdersQueryValidator(), new ListOrdersQuery(Guid.NewGuid(), "3", 0, 101)).ShouldBe(["status", "page", "pageSize"], ignoreOrder: true);

        var from = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        Keys(new AdminListOrdersQueryValidator(), new AdminListOrdersQuery(["Pending", "confirmed"], from, from.AddDays(1), "ZB-26")).ShouldBeEmpty();
        Keys(new AdminListOrdersQueryValidator(), new AdminListOrdersQuery(["Pending", "Nope"], from, from, new string('q', 101), Page: 0))
            .ShouldBe(["status", "to", "q", "page"], ignoreOrder: true);
        new AdminListOrdersQuery(["pending", "Pending", "bad", ""]).StatusFilter.ShouldBe([Zebda.Domain.Ordering.OrderStatus.Pending]);
    }
}
