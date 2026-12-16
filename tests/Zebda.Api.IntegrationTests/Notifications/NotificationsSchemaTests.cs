using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Notifications;

namespace Zebda.Api.IntegrationTests.Notifications;

/// <summary>P4 Part B AC 2: AddNotifications creates exactly <c>notifications.notifications</c> of docs/05 §3.8.</summary>
[Collection(ApiCollection.Name)]
public class NotificationsSchemaTests(ZebdaApiFactory factory)
{
    private const string Tz = "timestamp with time zone";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Schema_HasOnlyTheNotificationsTable_WithTheDocumentedColumns()
    {
        (await factory.QueryAsync("SELECT table_name FROM information_schema.tables WHERE table_schema = 'notifications'", r => r.GetString(0)))
            .ShouldBe(["notifications"]);

        var columns = await factory.QueryAsync(
            """
            SELECT column_name || ' ' || data_type || ' ' || is_nullable FROM information_schema.columns
            WHERE table_schema = 'notifications' AND table_name = 'notifications'
            """,
            r => r.GetString(0));

        columns.ShouldBe(
            [
                "id uuid NO", "customer_id uuid NO", "type text NO", "title text NO", "body text NO", "data jsonb NO", "dedupe_key text NO",
                $"read_at {Tz} YES", "push_status text NO", $"created_at {Tz} NO",
            ],
            ignoreOrder: true);
    }

    [Fact]
    public async Task Indexes_KeysAndChecks_MatchDesign()
    {
        var indexes = (await factory.QueryAsync(
                "SELECT indexname, indexdef FROM pg_indexes WHERE schemaname = 'notifications'",
                r => (Name: r.GetString(0), Definition: r.GetString(1))))
            .ToDictionary(i => i.Name, i => i.Definition);

        indexes.Keys.ShouldBe(
            ["pk_notifications", "ux_notifications_dedupe_key", "ix_notifications_customer_id_created_at", "ix_notifications_customer_id_unread"],
            ignoreOrder: true);
        indexes["ux_notifications_dedupe_key"].ShouldContain("UNIQUE INDEX");
        indexes["ux_notifications_dedupe_key"].ShouldEndWith("USING btree (dedupe_key)");
        indexes["ix_notifications_customer_id_created_at"].ShouldEndWith("USING btree (customer_id, created_at DESC)");
        indexes["ix_notifications_customer_id_unread"].ShouldEndWith("USING btree (customer_id) WHERE (read_at IS NULL)");

        var constraints = await factory.QueryAsync(
            "SELECT conname, contype::text FROM pg_constraint WHERE connamespace = 'notifications'::regnamespace",
            r => $"{r.GetString(0)}:{r.GetString(1)}");
        // No foreign key: the customer id belongs to Identity (one schema per module).
        constraints.ShouldBe(["pk_notifications:p", "ck_notifications_type:c", "ck_notifications_push_status:c"], ignoreOrder: true);
    }

    private const string Insert =
        "INSERT INTO notifications.notifications (id, customer_id, type, title, body, data, dedupe_key, push_status, created_at) " +
        "VALUES ('{0}', '{1}', '{2}', 't', 'b', '{{\"deepLink\": \"/orders/1\"}}', '{0}', '{3}', now())";

    [Theory]
    [InlineData("GroupInvite", "Pending")]
    [InlineData("OrderStatus", "Delivered")]
    [InlineData("orderstatus", "Sent")]
    public async Task Checks_RejectUnknownTypeAndPushStatus(string type, string pushStatus)
    {
        var sql = string.Format(System.Globalization.CultureInfo.InvariantCulture, Insert, Guid.CreateVersion7(), Guid.CreateVersion7(), type, pushStatus);

        var ex = await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.ExecuteAsync(sql));

        ex.SqlState.ShouldBe(Npgsql.PostgresErrorCodes.CheckViolation);
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Sent")]
    [InlineData("Failed")]
    [InlineData("Skipped")]
    public async Task EveryPushStatus_IsAccepted(string pushStatus) =>
        await factory.ExecuteAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, Insert, Guid.CreateVersion7(), Guid.CreateVersion7(), "OrderStatus", pushStatus));

    [Fact]
    public async Task DedupeKey_IsUnique()
    {
        var key = "order-status:" + Guid.CreateVersion7() + ":Confirmed";
        var sql = Insert.Replace("'{0}', '{3}'", $"'{key}', 'Pending'", StringComparison.Ordinal);
        await factory.ExecuteAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, sql, Guid.CreateVersion7(), Guid.CreateVersion7(), "OrderStatus"));

        var ex = await Should.ThrowAsync<Npgsql.PostgresException>(
            () => factory.ExecuteAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, sql, Guid.CreateVersion7(), Guid.CreateVersion7(), "OrderStatus")));

        ex.SqlState.ShouldBe(Npgsql.PostgresErrorCodes.UniqueViolation);
        ex.ConstraintName.ShouldBe("ux_notifications_dedupe_key");
    }

    [Fact]
    public async Task Entity_RoundTrips_WithCamelCaseData()
    {
        var customerId = Guid.CreateVersion7();
        var orderId = Guid.CreateVersion7();
        var createdAt = new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
        var notification = Notification.Create(
            customerId,
            NotificationType.OrderStatus,
            OrderStatusCopy.For("ZB-260042", "OutForDelivery", cancelledByCustomer: false)!,
            NotificationData.ForOrder(orderId),
            OrderStatusCopy.DedupeKey(orderId, "OutForDelivery"),
            createdAt);
        notification.RecordPush(PushStatus.Sent);
        notification.MarkRead(createdAt.AddMinutes(1));
        await using (var db = factory.CreateDbContext())
        {
            db.Notifications.Add(notification);
            await db.SaveChangesAsync(Ct);
        }

        (await factory.QueryAsync(
                $"SELECT type, push_status, data->>'deepLink', data->>'orderId', dedupe_key FROM notifications.notifications WHERE id = '{notification.Id}'",
                r => (r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4))))
            .ShouldBe([("OrderStatus", "Sent", $"/orders/{orderId}", orderId.ToString(), $"order-status:{orderId}:OutForDelivery")]);

        await using (var db = factory.CreateDbContext())
        {
            var loaded = await db.Notifications.AsNoTracking().SingleAsync(n => n.Id == notification.Id, Ct);
            loaded.CustomerId.ShouldBe(customerId);
            loaded.Title.ShouldBe("تحديث طلبك ZB-260042");
            loaded.Body.ShouldBe(notification.Body);
            loaded.Data.ShouldBe(NotificationData.ForOrder(orderId));
            loaded.PushStatus.ShouldBe(PushStatus.Sent);
            loaded.ReadAt.ShouldBe(createdAt.AddMinutes(1));
            loaded.CreatedAt.ShouldBe(createdAt);
        }
    }

    [Fact]
    public async Task DataWithoutOrderId_OmitsIt()
    {
        var notification = Notification.Create(
            Guid.CreateVersion7(), NotificationType.OrderStatus, new NotificationCopy("t", "b"), new NotificationData("/rewards"), Guid.CreateVersion7().ToString(), DateTimeOffset.UtcNow);
        await using (var db = factory.CreateDbContext())
        {
            db.Notifications.Add(notification);
            await db.SaveChangesAsync(Ct);
        }

        (await factory.QueryAsync($"SELECT data::text FROM notifications.notifications WHERE id = '{notification.Id}'", r => r.GetString(0)))
            .ShouldBe(["{\"deepLink\": \"/rewards\"}"]);

        await using var read = factory.CreateDbContext();
        (await read.Notifications.AsNoTracking().SingleAsync(n => n.Id == notification.Id, Ct)).Data.OrderId.ShouldBeNull();
    }
}
