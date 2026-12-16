using Zebda.Domain.Notifications;

namespace Zebda.Domain.Tests.Notifications;

/// <summary>05 §3.8 notification row: creation, push outcome recorded once, read once.</summary>
public sealed class NotificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid CustomerId = Guid.CreateVersion7();
    private static readonly Guid OrderId = Guid.CreateVersion7();
    private static readonly NotificationCopy Copy = new("تحديث طلبك ZB-260042", "بنجهز طلبك دلوقتي");

    private static Notification Create() =>
        Notification.Create(CustomerId, NotificationType.OrderStatus, Copy, NotificationData.ForOrder(OrderId), OrderStatusCopy.DedupeKey(OrderId, "Preparing"), Now);

    [Fact]
    public void Create_IsPendingAndUnread_WithEveryValue()
    {
        var notification = Create();

        notification.Id.ShouldNotBe(Guid.Empty);
        notification.Id.Version.ShouldBe(7);
        notification.CustomerId.ShouldBe(CustomerId);
        notification.Type.ShouldBe(NotificationType.OrderStatus);
        notification.Title.ShouldBe(Copy.Title);
        notification.Body.ShouldBe(Copy.Body);
        notification.Data.ShouldBe(new NotificationData($"/orders/{OrderId}", OrderId));
        notification.DedupeKey.ShouldBe($"order-status:{OrderId}:Preparing");
        notification.PushStatus.ShouldBe(PushStatus.Pending);
        notification.ReadAt.ShouldBeNull();
        notification.IsRead.ShouldBeFalse();
        notification.CreatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Create_RejectsMissingValues()
    {
        var data = NotificationData.ForOrder(OrderId);
        Should.Throw<ArgumentException>(() => Notification.Create(Guid.Empty, NotificationType.OrderStatus, Copy, data, "k", Now));
        Should.Throw<ArgumentNullException>(() => Notification.Create(CustomerId, NotificationType.OrderStatus, null!, data, "k", Now));
        Should.Throw<ArgumentNullException>(() => Notification.Create(CustomerId, NotificationType.OrderStatus, Copy, null!, "k", Now));
        Should.Throw<ArgumentException>(() => Notification.Create(CustomerId, NotificationType.OrderStatus, Copy with { Title = " " }, data, "k", Now));
        Should.Throw<ArgumentException>(() => Notification.Create(CustomerId, NotificationType.OrderStatus, Copy with { Body = "" }, data, "k", Now));
        Should.Throw<ArgumentException>(() => Notification.Create(CustomerId, NotificationType.OrderStatus, Copy, data, " ", Now));
        Should.Throw<ArgumentOutOfRangeException>(() => Notification.Create(CustomerId, (NotificationType)42, Copy, data, "k", Now));
    }

    [Theory]
    [InlineData(PushStatus.Sent)]
    [InlineData(PushStatus.Failed)]
    [InlineData(PushStatus.Skipped)]
    public void RecordPush_SetsTheOutcomeOnce(PushStatus outcome)
    {
        var notification = Create();

        notification.RecordPush(outcome);

        notification.PushStatus.ShouldBe(outcome);
        Should.Throw<InvalidOperationException>(() => notification.RecordPush(PushStatus.Sent));
        notification.PushStatus.ShouldBe(outcome);
    }

    [Theory]
    [InlineData(PushStatus.Pending)]
    [InlineData((PushStatus)42)]
    public void RecordPush_RejectsNonOutcomes(PushStatus outcome)
    {
        var notification = Create();

        Should.Throw<ArgumentOutOfRangeException>(() => notification.RecordPush(outcome));
        notification.PushStatus.ShouldBe(PushStatus.Pending);
    }

    [Fact]
    public void MarkRead_KeepsTheFirstReadTime()
    {
        var notification = Create();

        notification.MarkRead(Now.AddMinutes(5)).ShouldBeTrue();
        notification.MarkRead(Now.AddMinutes(9)).ShouldBeFalse();

        notification.ReadAt.ShouldBe(Now.AddMinutes(5));
        notification.IsRead.ShouldBeTrue();
    }

    [Fact]
    public void Data_ForOrder_IsTheOrderDeepLink()
    {
        var data = NotificationData.ForOrder(OrderId);

        data.DeepLink.ShouldBe($"/orders/{OrderId}");
        data.OrderId.ShouldBe(OrderId);
        new NotificationData("/rewards").OrderId.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("orders/1")]
    [InlineData("https://evil.example/x")]
    [InlineData("//evil.example/x")]
    public void Data_RejectsNonAppPaths(string deepLink) =>
        Should.Throw<ArgumentException>(() => new NotificationData(deepLink));

    [Fact]
    public void Data_RejectsAnEmptyOrderId() =>
        Should.Throw<ArgumentException>(() => new NotificationData("/orders/x", Guid.Empty));
}
