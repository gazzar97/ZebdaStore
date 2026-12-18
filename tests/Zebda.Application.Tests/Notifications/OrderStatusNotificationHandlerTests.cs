using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Notifications;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Application.Notifications.Handlers;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Notifications;

namespace Zebda.Application.Tests.Notifications;

/// <summary>
/// P4 Part B AC 3–4 (handler level, 04 §4.10): copy by status name, dedupe, commit before sending, outcomes, pruning,
/// no retry, and the push of a <c>Pending</c> row left by a crash.
/// </summary>
public sealed class OrderStatusNotificationHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid CustomerId = Guid.CreateVersion7();
    private static readonly Guid OrderId = Guid.CreateVersion7();

    private static readonly PushTarget Phone = new(Guid.CreateVersion7(), "token-phone", DevicePlatformKind.Android);
    private static readonly PushTarget Tablet = new(Guid.CreateVersion7(), "token-tablet", DevicePlatformKind.Android);
    private static readonly PushTarget Browser = new(Guid.CreateVersion7(), "token-browser", DevicePlatformKind.Web);

    private readonly List<string> _calls = [];
    private readonly FakeNotificationRepository _repository;
    private readonly IPushTokenDirectory _tokens = Substitute.For<IPushTokenDirectory>();
    private readonly IPushSender _sender = Substitute.For<IPushSender>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly FakeTimeProvider _time = new(Now);
    private readonly Dictionary<string, PushDeliveryOutcome> _outcomes = new(StringComparer.Ordinal);
    private IReadOnlyList<PushTarget> _targets = [Phone];

    public OrderStatusNotificationHandlerTests()
    {
        _repository = new FakeNotificationRepository(_calls);
        _tokens.GetTokensAsync(CustomerId, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _calls.Add("tokens");
            return Task.FromResult(_targets);
        });
        _tokens.When(t => t.RemoveTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())).Do(c => _calls.Add("remove:" + c.Arg<string>()));
        _sender.SendAsync(Arg.Any<PushMessage>(), Arg.Any<IReadOnlyList<PushTarget>>(), Arg.Any<CancellationToken>())
            .Returns(c =>
            {
                _calls.Add("send");
                IReadOnlyList<PushDelivery> deliveries = c.Arg<IReadOnlyList<PushTarget>>()
                    .Select(t => new PushDelivery(t, _outcomes.TryGetValue(t.Token, out var outcome) ? outcome : PushDeliveryOutcome.Sent))
                    .ToList();
                return deliveries;
            });
        _unitOfWork.When(u => u.SaveChangesAsync(Arg.Any<CancellationToken>())).Do(_ => _calls.Add("save"));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private OrderStatusNotificationHandler Handler() =>
        new(_repository, _tokens, _sender, _unitOfWork, _time, NullLogger<OrderStatusNotificationHandler>.Instance);

    private static OrderStatusChanged Event(OrderStatusKind to, OrderActorKind actor = OrderActorKind.Admin, OrderStatusKind? from = OrderStatusKind.Pending) =>
        new(OrderId, CustomerId, "ZB-260042", from, to, actor, Now);

    private Notification Stored => _repository.Rows.ShouldHaveSingleItem();

    [Theory]
    [InlineData(OrderStatusKind.Confirmed, "تم تأكيد طلبك وهنبدأ نجهزه")]
    [InlineData(OrderStatusKind.Preparing, "بنجهز طلبك دلوقتي")]
    [InlineData(OrderStatusKind.OutForDelivery, "طلبك في الطريق 🚚 جهّز المبلغ للدفع عند الاستلام")]
    [InlineData(OrderStatusKind.Delivered, "تم توصيل طلبك، بالهنا والشفا")]
    [InlineData(OrderStatusKind.Cancelled, "تم إلغاء طلبك، لو عندك استفسار كلمنا")]
    [InlineData(OrderStatusKind.Returned, "تم تسجيل إرجاع طلبك")]
    public async Task AdminStatus_StoresTheCopy_AndPushesIt(OrderStatusKind to, string body)
    {
        await Handler().HandleAsync(Event(to), Ct);

        var row = Stored;
        row.CustomerId.ShouldBe(CustomerId);
        row.Type.ShouldBe(NotificationType.OrderStatus);
        row.Title.ShouldBe("تحديث طلبك ZB-260042");
        row.Body.ShouldBe(body);
        row.Data.ShouldBe(new NotificationData($"/orders/{OrderId}", OrderId));
        row.DedupeKey.ShouldBe($"order-status:{OrderId}:{to}");
        row.CreatedAt.ShouldBe(Now);
        row.PushStatus.ShouldBe(PushStatus.Sent);

        await _sender.Received(1).SendAsync(
            new PushMessage(row.Id, CustomerId, "OrderStatus", row.Title, body, $"/orders/{OrderId}"),
            Arg.Is<IReadOnlyList<PushTarget>>(t => t.SequenceEqual(new[] { Phone })),
            Arg.Any<CancellationToken>());
        NotificationDeepLinks.IsAllowed(row.Data.DeepLink).ShouldBeTrue();
    }

    [Fact]
    public async Task SystemCancellation_IsNotified()
    {
        await Handler().HandleAsync(Event(OrderStatusKind.Cancelled, OrderActorKind.System), Ct);

        Stored.Body.ShouldBe("تم إلغاء طلبك، لو عندك استفسار كلمنا");
    }

    [Theory]
    [InlineData(OrderStatusKind.Pending, OrderActorKind.Customer)]
    [InlineData(OrderStatusKind.Pending, OrderActorKind.System)]
    [InlineData(OrderStatusKind.Cancelled, OrderActorKind.Customer)]
    public async Task PlacementAndCustomerCancellation_CreateNothing(OrderStatusKind to, OrderActorKind actor)
    {
        await Handler().HandleAsync(Event(to, actor, from: to == OrderStatusKind.Pending ? null : OrderStatusKind.Confirmed), Ct);

        _repository.Rows.ShouldBeEmpty();
        _calls.ShouldBeEmpty();
        _sender.ReceivedCalls().ShouldBeEmpty();
        _tokens.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Every status × actor: a notification exactly when the status is not <c>Pending</c> and not a customer cancellation.</summary>
    [Fact]
    public async Task EveryStatusAndActor_FollowsTheTriggerRule()
    {
        foreach (var to in Enum.GetValues<OrderStatusKind>())
        {
            foreach (var actor in Enum.GetValues<OrderActorKind>())
            {
                var repository = new FakeNotificationRepository([]);
                var handler = new OrderStatusNotificationHandler(repository, _tokens, _sender, _unitOfWork, _time, NullLogger<OrderStatusNotificationHandler>.Instance);

                await handler.HandleAsync(Event(to, actor), Ct);

                var expected = to != OrderStatusKind.Pending && !(to == OrderStatusKind.Cancelled && actor == OrderActorKind.Customer);
                repository.Rows.Count.ShouldBe(expected ? 1 : 0, $"{to} by {actor}");
            }
        }
    }

    [Fact]
    public async Task RowIsCommittedBeforeSending_AndTheOutcomeIsRecordedAfter()
    {
        _targets = [Phone, Tablet];
        _outcomes[Tablet.Token] = PushDeliveryOutcome.InvalidToken;

        await Handler().HandleAsync(Event(OrderStatusKind.Confirmed), Ct);

        _calls.ShouldBe(["insert", "get", "tokens", "send", "save", "remove:token-tablet"]);
        _repository.StatusAtInsert.ShouldBe(PushStatus.Pending);
    }

    /// <summary>B3 review finding 1: a failing prune propagates, but the outcome is already saved, so the retry never pushes again.</summary>
    [Fact]
    public async Task FailingPrune_Propagates_AndTheRetryDoesNotPushAgain()
    {
        _targets = [Phone, Tablet];
        _outcomes[Phone.Token] = PushDeliveryOutcome.Sent;
        _outcomes[Tablet.Token] = PushDeliveryOutcome.InvalidToken;
        var pruneFailure = new InvalidOperationException("database unavailable");
        _tokens.When(t => t.RemoveTokenAsync(Tablet.Token, Arg.Any<CancellationToken>())).Do(_ => throw pruneFailure);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => Handler().HandleAsync(Event(OrderStatusKind.Confirmed), Ct));

        thrown.ShouldBeSameAs(pruneFailure);
        Stored.PushStatus.ShouldBe(PushStatus.Sent);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _calls.IndexOf("save").ShouldBeLessThan(_calls.IndexOf("remove:token-tablet"));

        _calls.Clear();
        await Should.NotThrowAsync(() => Handler().HandleAsync(Event(OrderStatusKind.Confirmed), Ct));

        await _sender.Received(1).SendAsync(Arg.Any<PushMessage>(), Arg.Any<IReadOnlyList<PushTarget>>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _calls.ShouldBe(["insert", "get"]);
        await _tokens.Received(1).GetTokensAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _tokens.Received(1).RemoveTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        Stored.PushStatus.ShouldBe(PushStatus.Sent);
    }

    [Fact]
    public async Task NoTokens_IsSkipped_WithoutCallingTheSender()
    {
        _targets = [];

        await Handler().HandleAsync(Event(OrderStatusKind.Confirmed), Ct);

        Stored.PushStatus.ShouldBe(PushStatus.Skipped);
        _sender.ReceivedCalls().ShouldBeEmpty();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OneDeviceAccepted_IsSent_AndEachInvalidTokenIsRemoved()
    {
        _targets = [Phone, Tablet, Browser];
        _outcomes[Phone.Token] = PushDeliveryOutcome.InvalidToken;
        _outcomes[Tablet.Token] = PushDeliveryOutcome.Sent;
        _outcomes[Browser.Token] = PushDeliveryOutcome.Failed;

        await Handler().HandleAsync(Event(OrderStatusKind.Preparing), Ct);

        Stored.PushStatus.ShouldBe(PushStatus.Sent);
        await _sender.Received(1).SendAsync(Arg.Any<PushMessage>(), Arg.Any<IReadOnlyList<PushTarget>>(), Arg.Any<CancellationToken>());
        await _tokens.Received(1).RemoveTokenAsync(Phone.Token, Arg.Any<CancellationToken>());
        await _tokens.DidNotReceive().RemoveTokenAsync(Tablet.Token, Arg.Any<CancellationToken>());
        await _tokens.DidNotReceive().RemoveTokenAsync(Browser.Token, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EveryDeviceFailed_IsFailed_WithoutThrowing()
    {
        _targets = [Phone, Tablet];
        _outcomes[Phone.Token] = PushDeliveryOutcome.Failed;
        _outcomes[Tablet.Token] = PushDeliveryOutcome.Failed;

        await Handler().HandleAsync(Event(OrderStatusKind.Delivered), Ct);

        Stored.PushStatus.ShouldBe(PushStatus.Failed);
        await _tokens.DidNotReceive().RemoveTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _sender.Received(1).SendAsync(Arg.Any<PushMessage>(), Arg.Any<IReadOnlyList<PushTarget>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnlyInvalidTokens_IsFailed_AndPrunesThemAll()
    {
        _targets = [Phone, Tablet];
        _outcomes[Phone.Token] = PushDeliveryOutcome.InvalidToken;
        _outcomes[Tablet.Token] = PushDeliveryOutcome.InvalidToken;

        await Handler().HandleAsync(Event(OrderStatusKind.OutForDelivery), Ct);

        Stored.PushStatus.ShouldBe(PushStatus.Failed);
        await _tokens.Received(1).RemoveTokenAsync(Phone.Token, Arg.Any<CancellationToken>());
        await _tokens.Received(1).RemoveTokenAsync(Tablet.Token, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(PushStatus.Sent)]
    [InlineData(PushStatus.Failed)]
    [InlineData(PushStatus.Skipped)]
    public async Task SameEventAgain_AfterTheOutcome_DoesNothingMore(PushStatus earlier)
    {
        await Handler().HandleAsync(Event(OrderStatusKind.Confirmed), Ct);
        var first = Stored;
        first.PushStatus.ShouldBe(PushStatus.Sent);
        _repository.Replace(first, earlier);
        _sender.ClearReceivedCalls();
        _tokens.ClearReceivedCalls();
        _unitOfWork.ClearReceivedCalls();

        await Handler().HandleAsync(Event(OrderStatusKind.Confirmed), Ct);

        _repository.Rows.ShouldHaveSingleItem().PushStatus.ShouldBe(earlier);
        _sender.ReceivedCalls().ShouldBeEmpty();
        _tokens.ReceivedCalls().ShouldBeEmpty();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PendingRowLeftByACrash_IsPushedOnTheRetry()
    {
        var leftOver = Notification.Create(
            CustomerId,
            NotificationType.OrderStatus,
            OrderStatusCopy.For("ZB-260042", "Confirmed", cancelledByCustomer: false)!,
            NotificationData.ForOrder(OrderId),
            OrderStatusCopy.DedupeKey(OrderId, "Confirmed"),
            Now.AddMinutes(-5));
        _repository.Seed(leftOver);
        _time.Advance(TimeSpan.FromMinutes(5));

        await Handler().HandleAsync(Event(OrderStatusKind.Confirmed), Ct);

        var row = _repository.Rows.ShouldHaveSingleItem();
        row.ShouldBeSameAs(leftOver);
        row.PushStatus.ShouldBe(PushStatus.Sent);
        row.CreatedAt.ShouldBe(Now.AddMinutes(-5));
        await _sender.Received(1).SendAsync(
            Arg.Is<PushMessage>(m => m.NotificationId == leftOver.Id),
            Arg.Any<IReadOnlyList<PushTarget>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnknownStatusName_Throws_SoTheOutboxRowFailsVisibly()
    {
        var unknown = Event((OrderStatusKind)99);

        await Should.ThrowAsync<ArgumentException>(() => Handler().HandleAsync(unknown, Ct));
        _repository.Rows.ShouldBeEmpty();
    }

    [Fact]
    public async Task RowMissingAfterTheInsert_Throws()
    {
        _repository.LoseRows = true;

        await Should.ThrowAsync<InvalidOperationException>(() => Handler().HandleAsync(Event(OrderStatusKind.Confirmed), Ct));
        _sender.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task NullEvent_Throws() =>
        await Should.ThrowAsync<ArgumentNullException>(() => Handler().HandleAsync(null!, Ct));

    /// <summary>In-memory <see cref="INotificationRepository"/> keyed by dedupe key (the unique index).</summary>
    private sealed class FakeNotificationRepository(List<string> calls) : INotificationRepository
    {
        private readonly Dictionary<string, Notification> _rows = new(StringComparer.Ordinal);

        public IReadOnlyList<Notification> Rows => _rows.Values.ToList();

        public PushStatus? StatusAtInsert { get; private set; }

        public bool LoseRows { get; set; }

        public void Seed(Notification notification) => _rows[notification.DedupeKey] = notification;

        /// <summary>Simulates a row whose outcome was recorded as <paramref name="status"/> by an earlier delivery.</summary>
        public void Replace(Notification notification, PushStatus status)
        {
            var copy = Notification.Create(
                notification.CustomerId, notification.Type, new NotificationCopy(notification.Title, notification.Body), notification.Data, notification.DedupeKey, notification.CreatedAt);
            copy.RecordPush(status);
            _rows[notification.DedupeKey] = copy;
        }

        public Task<bool> AddIfAbsentAsync(Notification notification, CancellationToken cancellationToken)
        {
            calls.Add("insert");
            StatusAtInsert = notification.PushStatus;
            if (LoseRows)
            {
                return Task.FromResult(true);
            }

            return Task.FromResult(_rows.TryAdd(notification.DedupeKey, notification));
        }

        public Task<Notification?> GetByDedupeKeyAsync(string dedupeKey, CancellationToken cancellationToken)
        {
            calls.Add("get");
            return Task.FromResult(_rows.GetValueOrDefault(dedupeKey));
        }

        public Task<int> DeleteForCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Notification>> ListNewestAsync(Guid customerId, int limit, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> CountUnreadAsync(Guid customerId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> MarkReadAsync(Guid customerId, IReadOnlyCollection<Guid>? ids, DateTimeOffset now, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
