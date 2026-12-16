using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Domain.Notifications;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Notifications.Persistence;

/// <summary>
/// 05 §3.8 <c>notifications.notifications</c>: type and push-status CHECKs, unique <c>dedupe_key</c>, index
/// <c>(customer_id, created_at desc)</c> and the partial unread index. No FK to Identity (one schema per module).
/// </summary>
internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public const string DedupeKeyIndex = "ux_notifications_dedupe_key";

    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications", Schemas.Notifications, table =>
        {
            table.HasCheckConstraint("ck_notifications_type", In<NotificationType>("type"));
            table.HasCheckConstraint("ck_notifications_push_status", In<PushStatus>("push_status"));
        });
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Type).HasConversion<string>().IsRequired();
        builder.Property(n => n.Title).IsRequired();
        builder.Property(n => n.Body).IsRequired();
        builder.Property(n => n.Data)
            .HasConversion(d => NotificationDataJson.Serialize(d), json => NotificationDataJson.Deserialize(json))
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Property(n => n.DedupeKey).IsRequired();
        builder.Property(n => n.PushStatus).HasConversion<string>().IsRequired();
        builder.Ignore(n => n.IsRead);

        builder.HasIndex(n => n.DedupeKey).IsUnique().HasDatabaseName(DedupeKeyIndex);
        builder.HasIndex(n => new { n.CustomerId, n.CreatedAt }).IsDescending(false, true).HasDatabaseName("ix_notifications_customer_id_created_at");
        builder.HasIndex(n => n.CustomerId).HasFilter("read_at IS NULL").HasDatabaseName("ix_notifications_customer_id_unread");
    }

    private static string In<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(v => $"'{v}'"))})";
}

/// <summary>camelCase <c>{ "deepLink": …, "orderId": … }</c>; <c>orderId</c> omitted when absent.</summary>
internal static class NotificationDataJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Serialize(NotificationData data) => JsonSerializer.Serialize(new Document(data.DeepLink, data.OrderId), Options);

    public static NotificationData Deserialize(string json)
    {
        var document = JsonSerializer.Deserialize<Document>(json, Options) ?? throw new InvalidOperationException("Empty notification data.");
        return new NotificationData(document.DeepLink ?? string.Empty, document.OrderId);
    }

    private sealed record Document(string? DeepLink, Guid? OrderId);
}
