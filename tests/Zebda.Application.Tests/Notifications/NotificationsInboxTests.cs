using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Notifications;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Application.Notifications.Inbox;
using Zebda.Domain.Notifications;

namespace Zebda.Application.Tests.Notifications;

/// <summary>B4 (P4 Part B AC 5): the inbox query, the mark-read command and the request validator of 06 §2.2.</summary>
public sealed class NotificationsInboxTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Notification Row(Guid customerId, int minutesAgo, bool read = false)
    {
        var orderId = Guid.CreateVersion7();
        var notification = Notification.Create(
            customerId,
            NotificationType.OrderStatus,
            OrderStatusCopy.For("ZB-260042", "OutForDelivery", cancelledByCustomer: false)!,
            NotificationData.ForOrder(orderId),
            OrderStatusCopy.DedupeKey(orderId, "OutForDelivery"),
            Now.AddMinutes(-minutesAgo));
        if (read)
        {
            notification.MarkRead(Now);
        }

        return notification;
    }

    [Fact]
    public async Task List_MapsTheRows_InTheRepositoryOrder_WithTheUnreadCountOfAllRows()
    {
        var customerId = Guid.CreateVersion7();
        var newest = Row(customerId, 1);
        var older = Row(customerId, 5, read: true);
        var repository = Substitute.For<INotificationRepository>();
        repository.ListNewestAsync(customerId, ListNotificationsQueryHandler.MaxItems, Arg.Any<CancellationToken>()).Returns([newest, older]);
        repository.CountUnreadAsync(customerId, Arg.Any<CancellationToken>()).Returns(7);

        var response = await new ListNotificationsQueryHandler(repository).HandleAsync(new ListNotificationsQuery(customerId), Ct);

        ListNotificationsQueryHandler.MaxItems.ShouldBe(50);
        response.UnreadCount.ShouldBe(7);
        response.Items.Select(i => i.Id).ShouldBe([newest.Id, older.Id]);
        var first = response.Items[0];
        first.Type.ShouldBe(NotificationType.OrderStatus);
        first.Title.ShouldBe("تحديث طلبك ZB-260042");
        first.Body.ShouldBe(newest.Body);
        first.DeepLink.ShouldBe(newest.Data.DeepLink);
        first.IsRead.ShouldBeFalse();
        first.CreatedAt.ShouldBe(newest.CreatedAt.UtcDateTime);
        first.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
        response.Items[1].IsRead.ShouldBeTrue();
        response.Items.ShouldAllBe(i => NotificationDeepLinks.IsAllowed(i.DeepLink));
    }

    [Fact]
    public async Task List_Empty_ReturnsNoItemsAndZero()
    {
        var repository = Substitute.For<INotificationRepository>();
        repository.ListNewestAsync(default, default, Ct).ReturnsForAnyArgs([]);

        var response = await new ListNotificationsQueryHandler(repository).HandleAsync(new ListNotificationsQuery(Guid.CreateVersion7()), Ct);

        response.Items.ShouldBeEmpty();
        response.UnreadCount.ShouldBe(0);
    }

    [Fact]
    public async Task List_NullQuery_Throws() =>
        await Should.ThrowAsync<ArgumentNullException>(
            () => new ListNotificationsQueryHandler(Substitute.For<INotificationRepository>()).HandleAsync(null!, Ct));

    [Fact]
    public async Task MarkRead_Ids_MarksThoseIds_Deduplicated_AtNow()
    {
        var customerId = Guid.CreateVersion7();
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var repository = Substitute.For<INotificationRepository>();

        var result = await new MarkNotificationsReadHandler(repository, new FakeTimeProvider(Now))
            .HandleAsync(new MarkNotificationsReadCommand(customerId, new MarkNotificationsReadRequest([a, b, a])), Ct);

        result.IsSuccess.ShouldBeTrue();
        await repository.Received(1).MarkReadAsync(
            customerId,
            Arg.Is<IReadOnlyCollection<Guid>?>(ids => ids != null && ids.SequenceEqual(new[] { a, b })),
            Now,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarkRead_All_MarksEveryRow()
    {
        var customerId = Guid.CreateVersion7();
        var repository = Substitute.For<INotificationRepository>();

        var result = await new MarkNotificationsReadHandler(repository, new FakeTimeProvider(Now))
            .HandleAsync(new MarkNotificationsReadCommand(customerId, new MarkNotificationsReadRequest(All: true)), Ct);

        result.IsSuccess.ShouldBeTrue();
        await repository.Received(1).MarkReadAsync(customerId, null, Now, Arg.Any<CancellationToken>());
    }

    /// <summary><paramref name="idCount"/> −1 = no <c>ids</c>.</summary>
    [Theory]
    [InlineData(-1, null)]
    [InlineData(-1, false)]
    [InlineData(0, null)]
    public async Task MarkRead_WithoutIdsOrAll_Throws_AndMarksNothing(int idCount, bool? all)
    {
        var repository = Substitute.For<INotificationRepository>();

        await Should.ThrowAsync<ArgumentException>(
            () => new MarkNotificationsReadHandler(repository, new FakeTimeProvider(Now))
                .HandleAsync(new MarkNotificationsReadCommand(Guid.CreateVersion7(), Request(idCount, all)), Ct));

        await repository.DidNotReceiveWithAnyArgs().MarkReadAsync(default, default, default, Ct);
    }

    [Fact]
    public async Task MarkRead_NullCommand_Throws() =>
        await Should.ThrowAsync<ArgumentNullException>(
            () => new MarkNotificationsReadHandler(Substitute.For<INotificationRepository>(), new FakeTimeProvider(Now)).HandleAsync(null!, Ct));

    [Theory]
    [InlineData(1, null)]
    [InlineData(50, null)]
    [InlineData(3, false)]
    [InlineData(-1, true)]
    public void Validator_AcceptsIds1To50_OrAllTrue(int idCount, bool? all) =>
        new MarkNotificationsReadRequestValidator().Validate(Request(idCount, all)).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(2, true, "both")]
    [InlineData(0, true, "both")]
    [InlineData(-1, null, "neither")]
    [InlineData(-1, false, "neither")]
    [InlineData(0, null, "count")]
    [InlineData(0, false, "count")]
    [InlineData(51, null, "count")]
    public void Validator_RejectsEverythingElse_WithOneErrorOnIds(int idCount, bool? all, string kind)
    {
        var result = new MarkNotificationsReadRequestValidator().Validate(Request(idCount, all));

        result.IsValid.ShouldBeFalse();
        var error = result.Errors.ShouldHaveSingleItem();
        error.PropertyName.ShouldBe(nameof(MarkNotificationsReadRequest.Ids));
        error.ErrorMessage.ShouldBe(kind switch
        {
            "both" => MarkNotificationsReadRequestValidator.BothMessage,
            "neither" => MarkNotificationsReadRequestValidator.NeitherMessage,
            _ => MarkNotificationsReadRequestValidator.CountMessage,
        });
    }

    private static MarkNotificationsReadRequest Request(int idCount, bool? all) =>
        new(idCount < 0 ? null : Ids(idCount), all);

    private static Guid[] Ids(int count) => Enumerable.Range(0, count).Select(_ => Guid.CreateVersion7()).ToArray();
}
