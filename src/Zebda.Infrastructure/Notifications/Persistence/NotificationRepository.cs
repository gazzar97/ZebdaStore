using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Domain.Notifications;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Notifications.Persistence;

internal sealed class NotificationRepository(ZebdaDbContext dbContext) : INotificationRepository
{
    private const string InsertSql =
        """
        INSERT INTO notifications.notifications (id, customer_id, type, title, body, data, dedupe_key, read_at, push_status, created_at)
        VALUES (@id, @customer_id, @type, @title, @body, @data, @dedupe_key, NULL, @push_status, @created_at)
        ON CONFLICT (dedupe_key) DO NOTHING
        """;

    public async Task<bool> AddIfAbsentAsync(Notification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        if (dbContext.Database.CurrentTransaction is not null)
        {
            throw new InvalidOperationException("The notification row is committed before the push is sent; insert it outside a transaction.");
        }

        var inserted = await RawSql.ExecuteAsync(
            dbContext,
            InsertSql,
            [
                new NpgsqlParameter("id", notification.Id),
                new NpgsqlParameter("customer_id", notification.CustomerId),
                new NpgsqlParameter("type", notification.Type.ToString()),
                new NpgsqlParameter("title", notification.Title),
                new NpgsqlParameter("body", notification.Body),
                new NpgsqlParameter("data", NpgsqlDbType.Jsonb) { Value = NotificationDataJson.Serialize(notification.Data) },
                new NpgsqlParameter("dedupe_key", notification.DedupeKey),
                new NpgsqlParameter("push_status", notification.PushStatus.ToString()),
                new NpgsqlParameter("created_at", notification.CreatedAt),
            ],
            cancellationToken);
        return inserted == 1;
    }

    public Task<Notification?> GetByDedupeKeyAsync(string dedupeKey, CancellationToken cancellationToken) =>
        dbContext.Notifications.FirstOrDefaultAsync(n => n.DedupeKey == dedupeKey, cancellationToken);

    public Task<int> DeleteForCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
        dbContext.Notifications.Where(n => n.CustomerId == customerId).ExecuteDeleteAsync(cancellationToken);

    public async Task<IReadOnlyList<Notification>> ListNewestAsync(Guid customerId, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        return await dbContext.Notifications.AsNoTracking()
            .Where(n => n.CustomerId == customerId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountUnreadAsync(Guid customerId, CancellationToken cancellationToken) =>
        dbContext.Notifications.CountAsync(n => n.CustomerId == customerId && n.ReadAt == null, cancellationToken);

    public Task<int> MarkReadAsync(Guid customerId, IReadOnlyCollection<Guid>? ids, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var unread = dbContext.Notifications.Where(n => n.CustomerId == customerId && n.ReadAt == null);
        if (ids is not null)
        {
            var idList = ids.ToList();
            unread = unread.Where(n => idList.Contains(n.Id));
        }

        return unread.ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), cancellationToken);
    }
}
