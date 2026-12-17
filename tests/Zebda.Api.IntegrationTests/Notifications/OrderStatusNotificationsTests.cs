using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Domain.Notifications;
using Zebda.Infrastructure.Identity.Jobs;

namespace Zebda.Api.IntegrationTests.Notifications;

/// <summary>
/// P4 Part B AC 3, AC 4 (outcomes and pruning) and AC 6 (anonymisation) through the real outbox dispatcher, with the
/// fake push sender of the factory (no test reaches FCM).
/// </summary>
[Collection(ApiCollection.Name)]
public class OrderStatusNotificationsTests(ZebdaApiFactory factory)
{
    private static readonly Dictionary<string, string> Bodies = new(StringComparer.Ordinal)
    {
        ["Confirmed"] = "تم تأكيد طلبك وهنبدأ نجهزه",
        ["Preparing"] = "بنجهز طلبك دلوقتي",
        ["OutForDelivery"] = "طلبك في الطريق 🚚 جهّز المبلغ للدفع عند الاستلام",
        ["Delivered"] = "تم توصيل طلبك، بالهنا والشفا",
        ["Cancelled"] = "تم إلغاء طلبك، لو عندك استفسار كلمنا",
        ["Returned"] = "تم تسجيل إرجاع طلبك",
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewToken(string label) => $"b3-{label}-{Guid.NewGuid():N}";

    private static async Task RegisterTokenAsync(Buyer buyer, string deviceId, string token)
    {
        var response = await buyer.Client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId, platform = "Android", fcmToken = token }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<(Guid Id, string Number)> PlaceAsync(Buyer buyer, Guid variantId)
    {
        var body = await buyer.CheckoutAsync(variantId);
        return (body.GetProperty("orderId").GetGuid(), body.GetProperty("orderNumber").GetString()!);
    }

    private async Task<List<Notification>> RowsAsync(Guid customerId)
    {
        await using var db = factory.CreateDbContext();
        return await db.Notifications.AsNoTracking().Where(n => n.CustomerId == customerId).OrderBy(n => n.CreatedAt).ThenBy(n => n.Id).ToListAsync(Ct);
    }

    private async Task<string?> TokenOfAsync(Guid customerId, string deviceId)
    {
        await using var db = factory.CreateDbContext();
        var hash = IdentityTestHelpers.Sha256(deviceId);
        var devices = await db.CustomerDevices.AsNoTracking().Where(d => d.CustomerId == customerId).ToListAsync(Ct);
        return devices.Single(d => d.DeviceIdHash.SequenceEqual(hash)).FcmToken;
    }

    private Task ResetStatusEventsAsync(Guid orderId) =>
        factory.ExecuteAsync(
            $"UPDATE platform.outbox_messages SET processed_at = NULL, attempts = 0 WHERE type LIKE '%.OrderStatusChanged' AND payload->>'orderId' = '{orderId}'");

    [Fact]
    public async Task AdminStatuses_CreateOneRowEach_AndPushToEveryDevice()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var secondDevice = "b3-second-" + Guid.NewGuid().ToString("N");
        var tokens = new[] { NewToken("phone"), NewToken("tablet") };
        await RegisterTokenAsync(buyer, buyer.Session.DeviceId, tokens[0]);
        await RegisterTokenAsync(buyer, secondDevice, tokens[1]);
        var returned = await PlaceAsync(buyer, variantId);
        var cancelled = await PlaceAsync(buyer, variantId);

        await admin.AdvanceAsync(returned.Id, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        (await admin.AdminReturnAsync(returned.Id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.AdminCancelAsync(cancelled.Id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.DrainOutboxAsync();

        var expected = new[] { "Confirmed", "Preparing", "OutForDelivery", "Delivered", "Returned" }.Select(s => (returned, s))
            .Append((cancelled, "Cancelled"))
            .ToList();
        var rows = await RowsAsync(buyer.CustomerId);
        rows.Count.ShouldBe(expected.Count);
        var pushes = factory.Push.For(buyer.CustomerId);
        pushes.Count.ShouldBe(expected.Count);

        foreach (var ((orderId, number), status) in expected)
        {
            var row = rows.Where(r => r.DedupeKey == $"order-status:{orderId}:{status}").ShouldHaveSingleItem();
            row.Type.ShouldBe(NotificationType.OrderStatus);
            row.Title.ShouldBe($"تحديث طلبك {number}");
            row.Body.ShouldBe(Bodies[status]);
            row.Data.ShouldBe(new NotificationData($"/orders/{orderId}", orderId));
            row.PushStatus.ShouldBe(PushStatus.Sent);
            row.ReadAt.ShouldBeNull();

            var (message, targets) = pushes.Where(p => p.Message.NotificationId == row.Id).ShouldHaveSingleItem();
            message.ShouldBe(new PushMessage(row.Id, buyer.CustomerId, "OrderStatus", row.Title, row.Body, $"/orders/{orderId}"));
            targets.Select(t => t.Token).ShouldBe(tokens, ignoreOrder: true);
        }

        (await factory.QueryAsync(
                $"SELECT data->>'deepLink', data->>'orderId' FROM notifications.notifications WHERE dedupe_key = 'order-status:{cancelled.Id}:Cancelled'",
                r => (r.GetString(0), r.GetString(1))))
            .ShouldBe([($"/orders/{cancelled.Id}", cancelled.Id.ToString())]);
    }

    [Fact]
    public async Task PlacementAndCustomerCancellation_CreateNothing()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await RegisterTokenAsync(buyer, buyer.Session.DeviceId, NewToken("quiet"));
        var pending = await PlaceAsync(buyer, variantId);
        var confirmed = await PlaceAsync(buyer, variantId);
        (await buyer.Client.CustomerCancelAsync(pending.Id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await admin.AdvanceAsync(confirmed.Id, "Confirmed");
        (await buyer.Client.CustomerCancelAsync(confirmed.Id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await factory.DrainOutboxAsync();

        // Only the admin's confirmation is notified: no row for either placement or either customer cancellation.
        (await RowsAsync(buyer.CustomerId)).Select(r => r.DedupeKey).ShouldBe([$"order-status:{confirmed.Id}:Confirmed"]);
        factory.Push.For(buyer.CustomerId).Count.ShouldBe(1);
        (await factory.QueryAsync(
                $"SELECT count(*) FROM platform.outbox_messages WHERE type LIKE '%.OrderStatusChanged' AND payload->>'customerId' = '{buyer.CustomerId}' AND (processed_at IS NULL OR last_error IS NOT NULL)",
                r => r.GetInt64(0)))
            .Single().ShouldBe(0);
    }

    [Fact]
    public async Task SameEventTwice_GivesOneRowAndOnePush()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await RegisterTokenAsync(buyer, buyer.Session.DeviceId, NewToken("twice"));
        var order = await PlaceAsync(buyer, variantId);
        await admin.AdvanceAsync(order.Id, "Confirmed");
        await factory.DrainOutboxAsync();

        await ResetStatusEventsAsync(order.Id);
        await factory.DrainOutboxAsync();

        (await RowsAsync(buyer.CustomerId)).ShouldHaveSingleItem().PushStatus.ShouldBe(PushStatus.Sent);
        factory.Push.For(buyer.CustomerId).Count.ShouldBe(1);
    }

    [Fact]
    public async Task PendingRowLeftByACrash_IsPushedOnTheRetry()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await RegisterTokenAsync(buyer, buyer.Session.DeviceId, NewToken("crash"));
        var order = await PlaceAsync(buyer, variantId);
        await admin.AdvanceAsync(order.Id, "Confirmed");

        // An earlier attempt committed the row and crashed before sending (the outbox row stayed unprocessed).
        var leftOver = Guid.CreateVersion7();
        await factory.ExecuteAsync(
            $$"""
            INSERT INTO notifications.notifications (id, customer_id, type, title, body, data, dedupe_key, push_status, created_at)
            VALUES ('{{leftOver}}', '{{buyer.CustomerId}}', 'OrderStatus', 'تحديث طلبك {{order.Number}}', '{{Bodies["Confirmed"]}}',
                    '{"deepLink": "/orders/{{order.Id}}", "orderId": "{{order.Id}}"}', 'order-status:{{order.Id}}:Confirmed', 'Pending', now() - interval '1 minute')
            """);

        await factory.DrainOutboxAsync();

        var row = (await RowsAsync(buyer.CustomerId)).ShouldHaveSingleItem();
        row.Id.ShouldBe(leftOver);
        row.PushStatus.ShouldBe(PushStatus.Sent);
        factory.Push.For(buyer.CustomerId).ShouldHaveSingleItem().Message.NotificationId.ShouldBe(leftOver);
    }

    [Fact]
    public async Task NoToken_IsSkipped_WithoutAPush()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var order = await PlaceAsync(buyer, variantId);
        await admin.AdvanceAsync(order.Id, "Confirmed");

        await factory.DrainOutboxAsync();

        (await RowsAsync(buyer.CustomerId)).ShouldHaveSingleItem().PushStatus.ShouldBe(PushStatus.Skipped);
        factory.Push.For(buyer.CustomerId).ShouldBeEmpty();
    }

    [Fact]
    public async Task OneDeviceAccepted_IsSent_AndTheInvalidTokenIsCleared()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var (invalidDevice, failingDevice, acceptingDevice) = ("b3-a-" + Guid.NewGuid().ToString("N"), "b3-b-" + Guid.NewGuid().ToString("N"), buyer.Session.DeviceId);
        var (invalid, failing, accepting) = (NewToken("invalid"), NewToken("failing"), NewToken("accepting"));
        await RegisterTokenAsync(buyer, invalidDevice, invalid);
        await RegisterTokenAsync(buyer, failingDevice, failing);
        await RegisterTokenAsync(buyer, acceptingDevice, accepting);
        factory.Push.SetOutcome(invalid, PushDeliveryOutcome.InvalidToken);
        factory.Push.SetOutcome(failing, PushDeliveryOutcome.Failed);
        var order = await PlaceAsync(buyer, variantId);
        await admin.AdvanceAsync(order.Id, "Confirmed");

        await factory.DrainOutboxAsync();

        (await RowsAsync(buyer.CustomerId)).ShouldHaveSingleItem().PushStatus.ShouldBe(PushStatus.Sent);
        factory.Push.For(buyer.CustomerId).ShouldHaveSingleItem().Targets.Count.ShouldBe(3);
        (await TokenOfAsync(buyer.CustomerId, invalidDevice)).ShouldBeNull();
        (await TokenOfAsync(buyer.CustomerId, failingDevice)).ShouldBe(failing);
        (await TokenOfAsync(buyer.CustomerId, acceptingDevice)).ShouldBe(accepting);

        // The next status goes only to the devices that still have a token.
        await admin.AdvanceAsync(order.Id, "Preparing");
        await factory.DrainOutboxAsync();
        factory.Push.For(buyer.CustomerId)[^1].Targets.Select(t => t.Token).ShouldBe([failing, accepting], ignoreOrder: true);
    }

    [Fact]
    public async Task EveryDeviceFailed_IsFailed_AndTheOutboxRowIsProcessed()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var otherDevice = "b3-other-" + Guid.NewGuid().ToString("N");
        var (failing, invalid) = (NewToken("down"), NewToken("gone"));
        await RegisterTokenAsync(buyer, buyer.Session.DeviceId, failing);
        await RegisterTokenAsync(buyer, otherDevice, invalid);
        factory.Push.SetOutcome(failing, PushDeliveryOutcome.Failed);
        factory.Push.SetOutcome(invalid, PushDeliveryOutcome.InvalidToken);
        var order = await PlaceAsync(buyer, variantId);
        await admin.AdvanceAsync(order.Id, "Confirmed");

        await factory.DrainOutboxAsync();

        (await RowsAsync(buyer.CustomerId)).ShouldHaveSingleItem().PushStatus.ShouldBe(PushStatus.Failed);
        factory.Push.For(buyer.CustomerId).Count.ShouldBe(1);
        (await TokenOfAsync(buyer.CustomerId, otherDevice)).ShouldBeNull();
        (await TokenOfAsync(buyer.CustomerId, buyer.Session.DeviceId)).ShouldBe(failing);
        (await factory.QueryAsync(
                $"SELECT processed_at IS NOT NULL, attempts, last_error FROM platform.outbox_messages WHERE type LIKE '%.OrderStatusChanged' AND payload->>'orderId' = '{order.Id}'",
                r => (r.GetBoolean(0), r.GetInt32(1), r.IsDBNull(2) ? null : r.GetString(2))))
            .ShouldBe([(true, 0, (string?)null)]);

        // Never retried: dispatching again sends nothing more.
        await ResetStatusEventsAsync(order.Id);
        await factory.DrainOutboxAsync();
        factory.Push.For(buyer.CustomerId).Count.ShouldBe(1);
    }

    [Fact]
    public async Task Anonymisation_DeletesTheCustomersNotifications_Idempotently()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var bystander = await factory.NewBuyerAsync();
        var order = await PlaceAsync(buyer, variantId);
        var otherOrder = await PlaceAsync(bystander, variantId);
        await admin.AdvanceAsync(order.Id, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        await admin.AdvanceAsync(otherOrder.Id, "Confirmed");
        await factory.DrainOutboxAsync();
        (await RowsAsync(buyer.CustomerId)).Count.ShouldBe(4);
        (await buyer.Client.DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        using (factory.Clock.Travel(TimeSpan.FromDays(30).Add(TimeSpan.FromMinutes(1))))
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<AnonymiseCustomersJob>().RunAsync(Ct);
            }

            await factory.DrainOutboxAsync();
            (await RowsAsync(buyer.CustomerId)).ShouldBeEmpty();

            await factory.ExecuteAsync(
                $"UPDATE platform.outbox_messages SET processed_at = NULL, attempts = 0 WHERE type LIKE '%.CustomerAnonymized' AND payload->>'customerId' = '{buyer.CustomerId}'");
            await factory.DrainOutboxAsync();
        }

        (await RowsAsync(buyer.CustomerId)).ShouldBeEmpty();
        (await RowsAsync(bystander.CustomerId)).Count.ShouldBe(1);
        (await factory.QueryAsync(
                $"SELECT processed_at IS NOT NULL, last_error FROM platform.outbox_messages WHERE type LIKE '%.CustomerAnonymized' AND payload->>'customerId' = '{buyer.CustomerId}'",
                r => (r.GetBoolean(0), r.IsDBNull(1) ? null : r.GetString(1))))
            .ShouldBe([(true, (string?)null)]);
    }
}
