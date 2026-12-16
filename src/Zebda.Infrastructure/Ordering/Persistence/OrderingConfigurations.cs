using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Application.Ordering;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Domain.Ordering;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Ordering.Persistence;

internal static class OrderingChecks
{
    public static string In<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(v => $"'{v}'"))})";
}

/// <summary>
/// 05 §3.5 <c>ordering.orders</c>: status/amount CHECKs incl. the <c>total</c> equation, unique order number and
/// <c>(customer_id, idempotency_key)</c>, partial unique <c>group_order_id</c>, jsonb address snapshot, <c>xmin</c>.
/// Not auditable (the status history is the audit trail).
/// </summary>
internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", Schemas.Ordering, table =>
        {
            table.HasCheckConstraint("ck_orders_status", OrderingChecks.In<OrderStatus>("status"));
            table.HasCheckConstraint(
                "ck_orders_amounts",
                "subtotal >= 0 AND discount_total >= 0 AND credit_applied >= 0 AND delivery_fee >= 0 AND total >= 0");
            table.HasCheckConstraint("ck_orders_total", "total = subtotal - discount_total - credit_applied + delivery_fee");
        });
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.OrderNumber).IsRequired();
        builder.Property(o => o.Status).HasConversion<string>().IsRequired();
        builder.Property(o => o.CustomerName).IsRequired();
        builder.Property(o => o.CustomerPhone).IsRequired();
        builder.Property(o => o.IdempotencyKey).IsRequired();
        builder.Property(o => o.DeliveryAddress)
            .HasConversion(a => DeliveryAddressJson.Serialize(a), json => DeliveryAddressJson.Deserialize(json))
            .HasColumnType("jsonb")
            .IsRequired();
        builder.MapXmin();

        builder.HasIndex(o => o.OrderNumber).IsUnique().HasDatabaseName("ux_orders_order_number");
        builder.HasIndex(o => new { o.CustomerId, o.IdempotencyKey }).IsUnique().HasDatabaseName(OrderingConstraints.CustomerIdempotencyKey);
        builder.HasIndex(o => o.GroupOrderId).IsUnique().HasFilter("group_order_id IS NOT NULL").HasDatabaseName("ux_orders_group_order_id");
        builder.HasIndex(o => new { o.CustomerId, o.PlacedAt }).IsDescending(false, true);
        builder.HasIndex(o => new { o.Status, o.PlacedAt });
        builder.HasIndex(o => o.PlacedAt);

        builder.Ignore(o => o.Transitions);
        builder.Ignore(o => o.CancelledByCustomer);
        builder.HasMany(o => o.Items).WithOne().HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(o => o.Items).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_items");
        builder.HasMany(o => o.Discounts).WithOne().HasForeignKey(d => d.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(o => o.Discounts).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_discounts");
        builder.HasMany(o => o.History).WithOne().HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(o => o.History).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_history");
    }
}

/// <summary>05 §3.5 <c>ordering.order_items</c>: quantity 1–999, prices &gt; 0, <c>0 ≤ line_discount ≤ line_subtotal</c>, unique position.</summary>
internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items", Schemas.Ordering, table =>
        {
            table.HasCheckConstraint("ck_order_items_quantity", $"quantity BETWEEN {Order.MinQuantity} AND {Order.MaxQuantity}");
            table.HasCheckConstraint("ck_order_items_unit_price", "unit_price > 0");
            table.HasCheckConstraint("ck_order_items_unit_sale_price", "unit_sale_price IS NULL OR unit_sale_price > 0");
            table.HasCheckConstraint("ck_order_items_line_subtotal", "line_subtotal >= 0");
            table.HasCheckConstraint("ck_order_items_line_discount", "line_discount >= 0 AND line_discount <= line_subtotal");
        });
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.ProductName).IsRequired();
        builder.Property(i => i.VariantName).IsRequired();
        builder.Property(i => i.Sku).IsRequired();
        builder.Property(i => i.LineDiscount).HasDefaultValue(0L);
        builder.HasIndex(i => new { i.OrderId, i.Position }).IsUnique().HasDatabaseName("ux_order_items_order_position");
    }
}

/// <summary>05 §3.5 <c>ordering.order_discounts</c>: source CHECK (all four sources), amount &gt; 0.</summary>
internal sealed class OrderDiscountConfiguration : IEntityTypeConfiguration<OrderDiscount>
{
    public void Configure(EntityTypeBuilder<OrderDiscount> builder)
    {
        builder.ToTable("order_discounts", Schemas.Ordering, table =>
        {
            table.HasCheckConstraint("ck_order_discounts_source", OrderingChecks.In<OrderDiscountSource>("source"));
            table.HasCheckConstraint("ck_order_discounts_amount", "amount > 0");
        });
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Source).HasConversion<string>().IsRequired();
        builder.Property(d => d.Label).IsRequired();
    }
}

/// <summary>05 §3.5 <c>ordering.order_status_history</c>: status/actor CHECKs, index <c>(order_id, created_at)</c>.</summary>
internal sealed class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistoryEntry>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistoryEntry> builder)
    {
        builder.ToTable("order_status_history", Schemas.Ordering, table =>
        {
            table.HasCheckConstraint("ck_order_status_history_from_status", $"from_status IS NULL OR {OrderingChecks.In<OrderStatus>("from_status")}");
            table.HasCheckConstraint("ck_order_status_history_to_status", OrderingChecks.In<OrderStatus>("to_status"));
            table.HasCheckConstraint("ck_order_status_history_actor_type", OrderingChecks.In<OrderActorType>("actor_type"));
        });
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.Property(h => h.FromStatus).HasConversion<string>();
        builder.Property(h => h.ToStatus).HasConversion<string>().IsRequired();
        builder.Property(h => h.ActorType).HasConversion<string>().IsRequired();
        builder.HasIndex(h => new { h.OrderId, h.CreatedAt });
    }
}

/// <summary>
/// The camelCase jsonb of <c>orders.delivery_address</c> (05 §3.5): optional members are written as <c>null</c>;
/// coordinates are decimal degrees in JSON and integer microdegrees in the domain.
/// </summary>
internal static class DeliveryAddressJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Serialize(DeliveryAddressSnapshot address) => JsonSerializer.Serialize(
        new Document(
            address.Label,
            address.Governorate,
            address.CityArea,
            address.Street,
            address.Building,
            address.Floor,
            address.Apartment,
            address.Landmark,
            OrderAddressMapping.ToDegrees(address.LatitudeMicrodegrees),
            OrderAddressMapping.ToDegrees(address.LongitudeMicrodegrees)),
        Options);

    public static DeliveryAddressSnapshot Deserialize(string json)
    {
        var document = JsonSerializer.Deserialize<Document>(json, Options) ?? throw new InvalidOperationException("Empty delivery address.");
        return new DeliveryAddressSnapshot(
            document.Label,
            document.Governorate ?? string.Empty,
            document.CityArea ?? string.Empty,
            document.Street,
            document.Building,
            document.Floor,
            document.Apartment,
            document.Landmark,
            OrderAddressMapping.ToMicrodegrees(document.Latitude),
            OrderAddressMapping.ToMicrodegrees(document.Longitude));
    }

    private sealed record Document(
        string? Label,
        string? Governorate,
        string? CityArea,
        string? Street,
        string? Building,
        string? Floor,
        string? Apartment,
        string? Landmark,
        decimal? Latitude,
        decimal? Longitude);
}
