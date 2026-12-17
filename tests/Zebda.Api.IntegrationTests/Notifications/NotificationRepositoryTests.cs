using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Domain.Notifications;

namespace Zebda.Api.IntegrationTests.Notifications;

/// <summary>B3: the insert is <c>ON CONFLICT (dedupe_key) DO NOTHING</c> and auto-committed (never inside a transaction).</summary>
[Collection(ApiCollection.Name)]
public class NotificationRepositoryTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Notification New(Guid orderId, string body) => Notification.Create(
        Guid.CreateVersion7(),
        NotificationType.OrderStatus,
        new NotificationCopy("تحديث طلبك ZB-1", body),
        NotificationData.ForOrder(orderId),
        OrderStatusCopy.DedupeKey(orderId, "Confirmed"),
        DateTimeOffset.UtcNow);

    [Fact]
    public async Task AddIfAbsent_InsertsOnce_AndKeepsTheFirstRow()
    {
        var orderId = Guid.CreateVersion7();
        var first = New(orderId, "الأول");
        var second = New(orderId, "الثاني");

        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationRepository>();
        (await repository.AddIfAbsentAsync(first, Ct)).ShouldBeTrue();
        (await repository.AddIfAbsentAsync(second, Ct)).ShouldBeFalse();

        // Visible from another connection right away: committed before any push is sent.
        await using var db = factory.CreateDbContext();
        var stored = await db.Notifications.AsNoTracking().SingleAsync(n => n.DedupeKey == first.DedupeKey, Ct);
        stored.Id.ShouldBe(first.Id);
        stored.Body.ShouldBe("الأول");
        stored.PushStatus.ShouldBe(PushStatus.Pending);
        stored.Data.ShouldBe(NotificationData.ForOrder(orderId));
        (await repository.GetByDedupeKeyAsync(first.DedupeKey, Ct))!.Id.ShouldBe(first.Id);
        (await repository.GetByDedupeKeyAsync("order-status:missing", Ct)).ShouldBeNull();
    }

    [Fact]
    public async Task AddIfAbsent_InsideATransaction_Throws()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationRepository>();
        await using var transaction = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().BeginTransactionAsync(Ct);

        await Should.ThrowAsync<InvalidOperationException>(() => repository.AddIfAbsentAsync(New(Guid.CreateVersion7(), "داخل معاملة"), Ct));
    }
}
