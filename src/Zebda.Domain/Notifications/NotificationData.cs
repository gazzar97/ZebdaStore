namespace Zebda.Domain.Notifications;

/// <summary>
/// The <c>data</c> jsonb of a notification (05 §3.8): <c>deepLink</c> is always set (an app path; the allow-list of
/// 06 §2.2 is checked by the application), <c>orderId</c> for order notifications.
/// </summary>
public sealed record NotificationData
{
    public NotificationData(string deepLink, Guid? orderId = null)
    {
        if (string.IsNullOrWhiteSpace(deepLink) || !deepLink.StartsWith('/') || deepLink.StartsWith("//", StringComparison.Ordinal))
        {
            throw new ArgumentException("A deep link is an app path starting with a single '/'.", nameof(deepLink));
        }

        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("The order id must not be empty.", nameof(orderId));
        }

        DeepLink = deepLink;
        OrderId = orderId;
    }

    public string DeepLink { get; }

    public Guid? OrderId { get; }

    /// <summary><c>{ deepLink: "/orders/{id}", orderId }</c> of an <c>OrderStatus</c> notification (07 §4).</summary>
    public static NotificationData ForOrder(Guid orderId) => new($"/orders/{orderId}", orderId);
}
