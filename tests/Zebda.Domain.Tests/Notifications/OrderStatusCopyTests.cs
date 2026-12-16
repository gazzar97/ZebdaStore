using Zebda.Domain.Notifications;

namespace Zebda.Domain.Tests.Notifications;

/// <summary>07 §4 OrderStatus copy (D-053).</summary>
public sealed class OrderStatusCopyTests
{
    [Theory]
    [InlineData("Confirmed", "تم تأكيد طلبك وهنبدأ نجهزه")]
    [InlineData("Preparing", "بنجهز طلبك دلوقتي")]
    [InlineData("OutForDelivery", "طلبك في الطريق 🚚 جهّز المبلغ للدفع عند الاستلام")]
    [InlineData("Delivered", "تم توصيل طلبك، بالهنا والشفا")]
    [InlineData("Cancelled", "تم إلغاء طلبك، لو عندك استفسار كلمنا")]
    [InlineData("Returned", "تم تسجيل إرجاع طلبك")]
    public void EveryNotifiedStatus_HasItsBody_AndTheOrderNumberTitle(string status, string body)
    {
        var copy = OrderStatusCopy.For("ZB-260042", status, cancelledByCustomer: false);

        copy.ShouldBe(new NotificationCopy("تحديث طلبك ZB-260042", body));
    }

    [Fact]
    public void Placement_HasNoNotification() =>
        OrderStatusCopy.For("ZB-260042", "Pending", cancelledByCustomer: false).ShouldBeNull();

    [Fact]
    public void CancellationByTheCustomer_HasNoNotification() =>
        OrderStatusCopy.For("ZB-260042", "Cancelled", cancelledByCustomer: true).ShouldBeNull();

    [Theory]
    [InlineData("Confirmed")]
    [InlineData("Delivered")]
    [InlineData("Returned")]
    public void TheCustomerFlag_OnlyMattersForCancellations(string status) =>
        OrderStatusCopy.For("ZB-260042", status, cancelledByCustomer: true).ShouldNotBeNull();

    [Fact]
    public void NotifiedStatuses_AreEveryStatusButPending() =>
        OrderStatusCopy.NotifiedStatuses.ShouldBe(["Confirmed", "Preparing", "OutForDelivery", "Delivered", "Cancelled", "Returned"], ignoreOrder: true);

    [Fact]
    public void BodiesCarryNoAmountsOrDigits()
    {
        foreach (var status in OrderStatusCopy.NotifiedStatuses)
        {
            OrderStatusCopy.For("ZB-1", status, false)!.Body.Any(char.IsDigit).ShouldBeFalse(status);
        }
    }

    [Theory]
    [InlineData("Shipped")]
    [InlineData("confirmed")]
    public void UnknownStatusName_Throws(string status) =>
        Should.Throw<ArgumentException>(() => OrderStatusCopy.For("ZB-260042", status, false));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void EmptyArguments_Throw(string? value)
    {
        Should.Throw<ArgumentException>(() => OrderStatusCopy.For(value!, "Confirmed", false));
        Should.Throw<ArgumentException>(() => OrderStatusCopy.For("ZB-1", value!, false));
        Should.Throw<ArgumentException>(() => OrderStatusCopy.DedupeKey(Guid.NewGuid(), value!));
    }

    [Fact]
    public void DedupeKey_IsOrderStatusOrderIdStatus()
    {
        var orderId = Guid.Parse("01a27d13-0b38-7da8-8ccd-709955d0ebc8");

        OrderStatusCopy.DedupeKey(orderId, "Delivered").ShouldBe("order-status:01a27d13-0b38-7da8-8ccd-709955d0ebc8:Delivered");
    }
}
