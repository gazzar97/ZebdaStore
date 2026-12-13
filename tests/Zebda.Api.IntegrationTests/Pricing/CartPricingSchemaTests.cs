using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Pricing;

/// <summary>P3 AC 2: the AddCartAndPricing migration creates the cart and pricing tables of docs/05 §3.3, §3.4.</summary>
[Collection(ApiCollection.Name)]
public class CartPricingSchemaTests(ZebdaApiFactory factory)
{
    private const string Tz = "timestamp with time zone";

    public static TheoryData<string, string, string[]> ExpectedColumns => new()
    {
        { "cart", "carts", ["id uuid NO", "customer_id uuid NO", $"created_at {Tz} NO", $"updated_at {Tz} NO"] },
        { "cart", "cart_items", ["cart_id uuid NO", "variant_id uuid NO", "quantity integer NO", $"added_at {Tz} NO", $"updated_at {Tz} NO"] },
        {
            "pricing", "promotions",
            [
                "id uuid NO", "name text NO", "scope text NO", "target_ids ARRAY NO", "discount_type text NO", "value bigint NO",
                "min_subtotal bigint YES", "max_discount bigint YES", $"starts_at {Tz} NO", $"ends_at {Tz} YES", "priority integer NO",
                "is_stackable boolean NO", "status text NO", "created_by_admin_id uuid NO", $"created_at {Tz} NO", $"updated_at {Tz} NO",
            ]
        },
        {
            "pricing", "promo_codes",
            [
                "id uuid NO", "code text NO", "discount_type text NO", "value bigint NO", "min_subtotal bigint YES", "max_discount bigint YES",
                "usage_limit_total integer YES", "usage_limit_per_customer integer NO", "times_redeemed integer NO",
                "new_customers_only boolean NO", $"starts_at {Tz} NO", $"ends_at {Tz} YES", "is_stackable boolean NO", "status text NO",
                "created_by_admin_id uuid NO", $"created_at {Tz} NO", $"updated_at {Tz} NO",
            ]
        },
        {
            "pricing", "promo_code_redemptions",
            [
                "id uuid NO", "promo_code_id uuid NO", "customer_id uuid NO", "order_id uuid NO", "amount bigint NO", "status text NO",
                $"created_at {Tz} NO",
            ]
        },
    };

    [Theory]
    [MemberData(nameof(ExpectedColumns))]
    public async Task Table_HasDocumentedColumns(string schema, string table, string[] expected)
    {
        var columns = await factory.QueryAsync(
            $"""
            SELECT column_name || ' ' || data_type || ' ' || is_nullable FROM information_schema.columns
            WHERE table_schema = '{schema}' AND table_name = '{table}'
            """,
            r => r.GetString(0));

        columns.ShouldBe(expected, ignoreOrder: true);
    }

    [Fact]
    public async Task Indexes_MatchDesign()
    {
        var indexes = (await factory.QueryAsync(
            "SELECT indexname, indexdef FROM pg_indexes WHERE schemaname IN ('cart', 'pricing')",
            r => (Name: r.GetString(0), Definition: r.GetString(1))))
            .ToDictionary(i => i.Name, i => i.Definition);

        indexes["ix_carts_customer_id"].ShouldContain("UNIQUE INDEX");
        indexes["pk_cart_items"].ShouldEndWith("USING btree (cart_id, variant_id)");
        indexes["ux_promo_codes_code"].ShouldContain("UNIQUE INDEX");
        indexes["ux_promo_codes_code"].ShouldEndWith("USING btree (code)");
        indexes["ix_promotions_status"].ShouldEndWith("USING btree (status)");
        indexes["ix_promo_code_redemptions_promo_code_id_order_id"].ShouldContain("UNIQUE INDEX");
        indexes["ix_promo_code_redemptions_applied"].ShouldEndWith("USING btree (promo_code_id, customer_id) WHERE (status = 'Applied'::text)");
    }

    [Fact]
    public async Task Defaults_MatchDesign()
    {
        var defaults = (await factory.QueryAsync(
            "SELECT column_name, column_default FROM information_schema.columns WHERE table_schema = 'pricing' AND table_name = 'promo_codes' AND column_default IS NOT NULL",
            r => (r.GetString(0), r.GetString(1)))).ToDictionary(d => d.Item1, d => d.Item2);

        defaults["usage_limit_per_customer"].ShouldBe("1");
        defaults["times_redeemed"].ShouldBe("0");
    }

    [Fact]
    public async Task ForeignKeys_StayInsideTheirSchema()
    {
        var keys = await factory.QueryAsync(
            """
            SELECT conname, conrelid::regclass::text, confrelid::regclass::text, confdeltype::text FROM pg_constraint
            WHERE contype = 'f' AND connamespace IN ('cart'::regnamespace, 'pricing'::regnamespace)
            """,
            r => $"{r.GetString(1)}->{r.GetString(2)}:{r.GetString(3)}");

        keys.ShouldBe(["cart.cart_items->cart.carts:c", "pricing.promo_code_redemptions->pricing.promo_codes:r"], ignoreOrder: true);
    }

    [Theory]
    [InlineData("INSERT INTO cart.carts VALUES ('{0}', '{1}', now(), now()); INSERT INTO cart.cart_items VALUES ('{0}', '{1}', 0, now(), now())")]
    [InlineData("INSERT INTO cart.carts VALUES ('{0}', '{1}', now(), now()); INSERT INTO cart.cart_items VALUES ('{0}', '{1}', 1000, now(), now())")]
    [InlineData("INSERT INTO pricing.promotions VALUES ('{0}', 'x', 'Cart', ARRAY['{1}']::uuid[], 'Percent', 100, NULL, NULL, now(), NULL, 0, false, 'Draft', '{1}', now(), now())")]
    [InlineData("INSERT INTO pricing.promotions VALUES ('{0}', 'x', 'Product', ARRAY[]::uuid[], 'Percent', 100, NULL, NULL, now(), NULL, 0, false, 'Draft', '{1}', now(), now())")]
    [InlineData("INSERT INTO pricing.promotions VALUES ('{0}', 'x', 'Cart', ARRAY[]::uuid[], 'Fixed', 100, NULL, 50, now(), NULL, 0, false, 'Draft', '{1}', now(), now())")]
    [InlineData("INSERT INTO pricing.promotions VALUES ('{0}', 'x', 'Cart', ARRAY[]::uuid[], 'Percent', 100, NULL, NULL, now(), now() - interval '1 day', 0, false, 'Draft', '{1}', now(), now())")]
    [InlineData("INSERT INTO pricing.promotions VALUES ('{0}', 'x', 'Cart', ARRAY[]::uuid[], 'Percent', 100, NULL, NULL, now(), NULL, 0, false, 'Live', '{1}', now(), now())")]
    [InlineData("INSERT INTO pricing.promotions VALUES ('{0}', 'x', 'Cart', ARRAY[]::uuid[], 'Percent', 0, NULL, NULL, now(), NULL, 0, false, 'Draft', '{1}', now(), now())")]
    [InlineData("INSERT INTO platform.app_settings VALUES ('rewards', '{{}}', '{1}', now())")]
    public async Task Checks_RejectInvalidRows(string sqlFormat)
    {
        var sql = string.Format(System.Globalization.CultureInfo.InvariantCulture, sqlFormat, Guid.CreateVersion7(), Guid.CreateVersion7());

        var ex = await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.ExecuteAsync(sql));

        ex.SqlState.ShouldBe(Npgsql.PostgresErrorCodes.CheckViolation);
    }
}
