using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 2: the AddOrdering migration creates the ordering tables, sequence and checks of docs/05 §3.5 and the stock-movement index of §3.2.</summary>
[Collection(ApiCollection.Name)]
public class OrderingSchemaTests(ZebdaApiFactory factory)
{
    private const string Tz = "timestamp with time zone";

    public static TheoryData<string, string[]> ExpectedColumns => new()
    {
        {
            "orders",
            [
                "id uuid NO", "order_number text NO", "customer_id uuid NO", "group_order_id uuid YES", "status text NO", "delivery_address jsonb NO",
                "customer_name text NO", "customer_phone text NO", "subtotal bigint NO", "discount_total bigint NO", "credit_applied bigint NO",
                "delivery_fee bigint NO", "total bigint NO", "promo_code text YES", "notes text YES", $"placed_at {Tz} NO", $"confirmed_at {Tz} YES",
                $"delivered_at {Tz} YES", $"cancelled_at {Tz} YES", $"returned_at {Tz} YES", "cancellation_reason text YES", "idempotency_key text NO",
                $"updated_at {Tz} NO",
            ]
        },
        {
            "order_items",
            [
                "id uuid NO", "order_id uuid NO", "position integer NO", "variant_id uuid NO", "product_id uuid NO", "product_name text NO",
                "variant_name text NO", "sku text NO", "image_id uuid YES", "unit_price bigint NO", "unit_sale_price bigint YES", "quantity integer NO",
                "line_subtotal bigint NO", "line_discount bigint NO", "added_by_customer_id uuid NO",
            ]
        },
        { "order_discounts", ["id uuid NO", "order_id uuid NO", "position integer NO", "source text NO", "source_id uuid YES", "label text NO", "amount bigint NO"] },
        {
            "order_status_history",
            ["id uuid NO", "order_id uuid NO", "from_status text YES", "to_status text NO", "actor_type text NO", "actor_id uuid YES", "reason text YES", $"created_at {Tz} NO"]
        },
    };

    [Theory]
    [MemberData(nameof(ExpectedColumns))]
    public async Task Table_HasDocumentedColumns(string table, string[] expected)
    {
        var columns = await factory.QueryAsync(
            $"""
            SELECT column_name || ' ' || data_type || ' ' || is_nullable FROM information_schema.columns
            WHERE table_schema = 'ordering' AND table_name = '{table}'
            """,
            r => r.GetString(0));

        columns.ShouldBe(expected, ignoreOrder: true);
    }

    [Fact]
    public async Task Sequence_StartsAt260001()
    {
        var sequence = await factory.QueryAsync(
            "SELECT start_value, increment_by, cycle FROM pg_sequences WHERE schemaname = 'ordering' AND sequencename = 'order_number_seq'",
            r => (r.GetInt64(0), r.GetInt64(1), r.GetBoolean(2)));

        sequence.ShouldBe([(260001L, 1L, false)]);
    }

    [Fact]
    public async Task Indexes_KeysAndXmin_MatchDesign()
    {
        var indexes = (await factory.QueryAsync(
                "SELECT indexname, indexdef FROM pg_indexes WHERE schemaname = 'ordering' OR indexname = 'ux_stock_movements_order_variant_reason'",
                r => (Name: r.GetString(0), Definition: r.GetString(1))))
            .ToDictionary(i => i.Name, i => i.Definition);

        indexes["ux_orders_order_number"].ShouldContain("UNIQUE INDEX");
        indexes["ux_orders_customer_idempotency_key"].ShouldEndWith("USING btree (customer_id, idempotency_key)");
        indexes["ux_orders_customer_idempotency_key"].ShouldContain("UNIQUE INDEX");
        indexes["ux_orders_group_order_id"].ShouldEndWith("USING btree (group_order_id) WHERE (group_order_id IS NOT NULL)");
        indexes["ix_orders_customer_id_placed_at"].ShouldEndWith("USING btree (customer_id, placed_at DESC)");
        indexes["ix_orders_status_placed_at"].ShouldEndWith("USING btree (status, placed_at)");
        indexes["ix_orders_placed_at"].ShouldEndWith("USING btree (placed_at)");
        indexes["ux_order_items_order_position"].ShouldEndWith("USING btree (order_id, \"position\")");
        indexes["ux_stock_movements_order_variant_reason"].ShouldEndWith("USING btree (reference_id, variant_id, reason) WHERE (reference_id IS NOT NULL)");

        var keys = await factory.QueryAsync(
            "SELECT conrelid::regclass::text, confrelid::regclass::text, confdeltype::text FROM pg_constraint WHERE contype = 'f' AND connamespace = 'ordering'::regnamespace",
            r => $"{r.GetString(0)}->{r.GetString(1)}:{r.GetString(2)}");
        keys.ShouldBe(
            ["ordering.order_items->ordering.orders:c", "ordering.order_discounts->ordering.orders:c", "ordering.order_status_history->ordering.orders:c"],
            ignoreOrder: true);

        await using var db = factory.CreateDbContext();
        db.Model.FindEntityType(typeof(Zebda.Domain.Ordering.Order))!.FindProperty("xmin")!.IsConcurrencyToken.ShouldBeTrue();
    }

    private const string Order =
        "INSERT INTO ordering.orders (id, order_number, customer_id, status, delivery_address, customer_name, customer_phone, subtotal, discount_total, credit_applied, delivery_fee, total, placed_at, idempotency_key, updated_at) " +
        "VALUES ('{0}', 'T-{0}', '{1}', '{2}', '{{}}', 'x', 'x', {3}, {4}, 0, 100, {5}, now(), '{0}', now())";

    private static string Item(long subtotal, long discount, int quantity, long price = 100) =>
        "; INSERT INTO ordering.order_items (id, order_id, position, variant_id, product_id, product_name, variant_name, sku, unit_price, quantity, line_subtotal, line_discount, added_by_customer_id) " +
        $"VALUES ('{{1}}', '{{0}}', 0, '{{1}}', '{{1}}', 'x', 'x', 'x', {price}, {quantity}, {subtotal}, {discount}, '{{1}}')";

    public static TheoryData<string> InvalidRows => new()
    {
        Order.Replace("{2}", "Shipped", StringComparison.Ordinal).Replace("{3}", "100", StringComparison.Ordinal).Replace("{4}", "0", StringComparison.Ordinal).Replace("{5}", "200", StringComparison.Ordinal),
        Order.Replace("{2}", "Pending", StringComparison.Ordinal).Replace("{3}", "100", StringComparison.Ordinal).Replace("{4}", "0", StringComparison.Ordinal).Replace("{5}", "201", StringComparison.Ordinal),
        Order.Replace("{2}", "Pending", StringComparison.Ordinal).Replace("{3}", "100", StringComparison.Ordinal).Replace("{4}", "-1", StringComparison.Ordinal).Replace("{5}", "201", StringComparison.Ordinal),
        Valid() + Item(100, 101, 1),
        Valid() + Item(100, 0, 0),
        Valid() + Item(100, 0, 1000),
        Valid() + Item(100, 0, 1, price: 0),
        Valid() + "; INSERT INTO ordering.order_discounts (id, order_id, position, source, label, amount) VALUES ('{1}', '{0}', 0, 'Coupon', 'x', 1)",
        Valid() + "; INSERT INTO ordering.order_discounts (id, order_id, position, source, label, amount) VALUES ('{1}', '{0}', 0, 'Promotion', 'x', 0)",
        Valid() + "; INSERT INTO ordering.order_status_history (id, order_id, to_status, actor_type, created_at) VALUES ('{1}', '{0}', 'Pending', 'Robot', now())",
        Valid() + "; INSERT INTO ordering.order_status_history (id, order_id, from_status, to_status, actor_type, created_at) VALUES ('{1}', '{0}', 'Lost', 'Pending', 'System', now())",
    };

    private static string Valid() =>
        Order.Replace("{2}", "Pending", StringComparison.Ordinal).Replace("{3}", "100", StringComparison.Ordinal).Replace("{4}", "0", StringComparison.Ordinal).Replace("{5}", "200", StringComparison.Ordinal);

    [Theory]
    [MemberData(nameof(InvalidRows))]
    public async Task Checks_RejectInvalidRows(string sqlFormat)
    {
        var sql = string.Format(System.Globalization.CultureInfo.InvariantCulture, sqlFormat, Guid.CreateVersion7(), Guid.CreateVersion7());

        var ex = await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.ExecuteAsync(sql));

        ex.SqlState.ShouldBe(Npgsql.PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task ValidRow_IsAccepted()
    {
        var sql = string.Format(System.Globalization.CultureInfo.InvariantCulture, Valid() + Item(100, 100, 1), Guid.CreateVersion7(), Guid.CreateVersion7());

        await factory.ExecuteAsync(sql);
    }
}
