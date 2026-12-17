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
}
