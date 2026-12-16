namespace Zebda.Domain.Notifications;

/// <summary>Title and body of a notification, as stored and as sent in the push.</summary>
public sealed record NotificationCopy(string Title, string Body);

/// <summary>
/// Arabic copy of <c>OrderStatus</c> notifications (07 §4, D-053): title «تحديث طلبك {orderNumber}», one body per
/// status. No notification for the placement (<c>Pending</c>) or for a cancellation by the customer; no amounts and no
/// admin reasons. The status is passed by name (the names of the Ordering status enum and its integration-event
/// mirror), because the Notifications domain must not reference the Ordering domain (04 §4.2).
/// </summary>
public static class OrderStatusCopy
{
    public const string TitlePrefix = "تحديث طلبك ";

    private static readonly Dictionary<string, string> Bodies = new(StringComparer.Ordinal)
    {
        ["Confirmed"] = "تم تأكيد طلبك وهنبدأ نجهزه",
        ["Preparing"] = "بنجهز طلبك دلوقتي",
        ["OutForDelivery"] = "طلبك في الطريق 🚚 جهّز المبلغ للدفع عند الاستلام",
        ["Delivered"] = "تم توصيل طلبك، بالهنا والشفا",
        ["Cancelled"] = "تم إلغاء طلبك، لو عندك استفسار كلمنا",
        ["Returned"] = "تم تسجيل إرجاع طلبك",
    };

    /// <summary>The statuses that produce a notification (every order status except <c>Pending</c>).</summary>
    public static IReadOnlyCollection<string> NotifiedStatuses => Bodies.Keys;

    /// <summary>
    /// The copy for an order reaching <paramref name="toStatus"/>, or <c>null</c> when no notification is sent
    /// (<c>Pending</c>, or <c>Cancelled</c> by the customer).
    /// </summary>
    /// <exception cref="ArgumentException">Unknown status name or empty order number.</exception>
    public static NotificationCopy? For(string orderNumber, string toStatus, bool cancelledByCustomer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(toStatus);

        if (toStatus == "Pending" || (toStatus == "Cancelled" && cancelledByCustomer))
        {
            return null;
        }

        return Bodies.TryGetValue(toStatus, out var body)
            ? new NotificationCopy(TitlePrefix + orderNumber, body)
            : throw new ArgumentException($"Unknown order status '{toStatus}'.", nameof(toStatus));
    }

    /// <summary><c>order-status:{orderId}:{toStatus}</c> (05 §3.8): a status is reached at most once per order.</summary>
    public static string DedupeKey(Guid orderId, string toStatus)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toStatus);
        return $"order-status:{orderId}:{toStatus}";
    }
}
