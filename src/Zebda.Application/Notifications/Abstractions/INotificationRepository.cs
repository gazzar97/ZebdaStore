using Zebda.Domain.Notifications;

namespace Zebda.Application.Notifications.Abstractions;

/// <summary>Persistence of <c>notifications.notifications</c> (05 §3.8).</summary>
public interface INotificationRepository
{
    /// <summary>
    /// <c>INSERT … ON CONFLICT (dedupe_key) DO NOTHING</c> as its own auto-committed statement (04 §4.10: the row is
    /// committed before the push is sent), so it must not run inside a transaction. Returns <c>true</c> when the row was
    /// inserted, <c>false</c> when a row with the same dedupe key already existed.
    /// </summary>
    Task<bool> AddIfAbsentAsync(Notification notification, CancellationToken cancellationToken);

    /// <summary>The (tracked) row with <paramref name="dedupeKey"/>, or <c>null</c>.</summary>
    Task<Notification?> GetByDedupeKeyAsync(string dedupeKey, CancellationToken cancellationToken);

    /// <summary>Deletes every notification of the customer (anonymisation, 05 §5); returns the number of rows deleted.</summary>
    Task<int> DeleteForCustomerAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>
    /// The customer's newest <paramref name="limit"/> notifications (untracked), newest first: <c>created_at</c> desc,
    /// then id desc (UUID v7) as the tie-breaker. Uses <c>ix_notifications_customer_id_created_at</c>.
    /// </summary>
    Task<IReadOnlyList<Notification>> ListNewestAsync(Guid customerId, int limit, CancellationToken cancellationToken);

    /// <summary>Number of the customer's unread rows (all of them; partial index <c>ix_notifications_customer_id_unread</c>).</summary>
    Task<int> CountUnreadAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>
    /// Sets <c>read_at = now</c> on the customer's unread rows in one <c>UPDATE</c> (06 §2.2): only rows of
    /// <paramref name="ids"/> when given, every unread row when <c>null</c>. Rows of other customers and unknown ids are
    /// ignored; rows already read keep their <c>read_at</c> (<c>WHERE read_at IS NULL</c>, the rule of
    /// <see cref="Notification.MarkRead"/>). Returns the number of rows marked.
    /// </summary>
    Task<int> MarkReadAsync(Guid customerId, IReadOnlyCollection<Guid>? ids, DateTimeOffset now, CancellationToken cancellationToken);
}
