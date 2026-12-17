using NSubstitute;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Notifications;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Application.Notifications.Handlers;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Identity;
using Zebda.Domain.Notifications;

namespace Zebda.Application.Tests.Notifications;

/// <summary>
/// B1/B2 conditions for B3: the order-status names reach <see cref="OrderStatusCopy"/> intact, the device platform
/// mirror keeps the Identity names, the anonymisation handler and the deep-link allow-list of 06 §2.2.
/// </summary>
public sealed class NotificationsSupportTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>B1 review finding 2 (b): every <see cref="OrderStatusKind"/> name is known to the copy.</summary>
    [Fact]
    public void OrderStatusCopy_CoversEveryOrderStatusKind()
    {
        foreach (var name in Enum.GetNames<OrderStatusKind>())
        {
            foreach (var cancelledByCustomer in new[] { false, true })
            {
                var copy = Should.NotThrow(() => OrderStatusCopy.For("ZB-260001", name, cancelledByCustomer));

                var expectNull = name == nameof(OrderStatusKind.Pending) || (name == nameof(OrderStatusKind.Cancelled) && cancelledByCustomer);
                (copy is null).ShouldBe(expectNull, $"{name}, cancelledByCustomer: {cancelledByCustomer}");
            }
        }

        Enum.GetNames<OrderStatusKind>().Where(n => n != nameof(OrderStatusKind.Pending))
            .ShouldBe(OrderStatusCopy.NotifiedStatuses, ignoreOrder: true);
    }

    /// <summary>B2 review condition 1: <see cref="PushTarget"/> platforms are mapped from the Identity device platform by name.</summary>
    [Fact]
    public void DevicePlatformKind_MatchesDevicePlatform_ByNameAndOrder() =>
        Enum.GetNames<DevicePlatformKind>().ShouldBe(Enum.GetNames<DevicePlatform>());

    [Fact]
    public async Task Anonymization_DeletesTheCustomersNotifications()
    {
        var repository = Substitute.For<INotificationRepository>();
        var customerId = Guid.CreateVersion7();

        await new NotificationsAnonymizationHandler(repository).HandleAsync(new CustomerAnonymized(customerId), Ct);

        await repository.Received(1).DeleteForCustomerAsync(customerId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Anonymization_NullEvent_Throws() =>
        await Should.ThrowAsync<ArgumentNullException>(
            () => new NotificationsAnonymizationHandler(Substitute.For<INotificationRepository>()).HandleAsync(null!, Ct));

    [Theory]
    [InlineData("/orders")]
    [InlineData("/notifications")]
    [InlineData("/cart")]
    [InlineData("/home")]
    [InlineData("/orders/0193f3a4-1c2b-7d3e-8f40-5a6b7c8d9e0f")]
    public void DeepLinks_AllowTheListedPaths(string link) => NotificationDeepLinks.IsAllowed(link).ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("/orders/")]
    [InlineData("/orders/123")]
    [InlineData("/orders/0193f3a4-1c2b-7d3e-8f40-5a6b7c8d9e0f/extra")]
    [InlineData("/orders/{0193f3a4-1c2b-7d3e-8f40-5a6b7c8d9e0f}")]
    [InlineData("/orders/0193f3a41c2b7d3e8f405a6b7c8d9e0f")]
    [InlineData("/orders/../admin")]
    [InlineData("/Orders")]
    [InlineData("/home/")]
    [InlineData("/rewards")]
    [InlineData("/group-orders/0193f3a4-1c2b-7d3e-8f40-5a6b7c8d9e0f")]
    [InlineData("https://evil.example/orders")]
    [InlineData("//evil.example")]
    [InlineData("orders")]
    public void DeepLinks_RejectEverythingElse(string? link) => NotificationDeepLinks.IsAllowed(link).ShouldBeFalse();

    [Fact]
    public void OrderNotificationLink_IsOnTheAllowList() =>
        NotificationDeepLinks.IsAllowed(NotificationData.ForOrder(Guid.CreateVersion7()).DeepLink).ShouldBeTrue();
}
