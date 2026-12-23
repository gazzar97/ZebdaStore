using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 2: the AddCatalog migration creates the catalog tables of docs/05 §3.2.</summary>
[Collection(ApiCollection.Name)]
public class CatalogSchemaTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string Tz = "timestamp with time zone";

    public static TheoryData<string, string[]> ExpectedColumns => new()
    {
        {
            "categories",
            [
                "id uuid NO", "parent_id uuid YES", "name text NO", "slug text YES", "image_id uuid YES", "sort_order integer NO",
                "is_active boolean NO", $"created_at {Tz} NO", $"updated_at {Tz} NO",
            ]
        },
        {
            "products",
            [
                "id uuid NO", "name text NO", "name_normalized text NO", "description text YES", "category_id uuid NO", "is_active boolean NO",
                $"created_at {Tz} NO", $"updated_at {Tz} NO",
            ]
        },
        {
            "product_variants",
            [
                "id uuid NO", "product_id uuid NO", "name text NO", "sku text NO", "price bigint NO", "sale_price bigint YES",
                $"sale_starts_at {Tz} YES", $"sale_ends_at {Tz} YES", "stock_qty integer NO", "low_stock_threshold integer NO",
                "max_per_order integer YES", "sort_order integer NO", "is_active boolean NO", "version integer NO",
                $"created_at {Tz} NO", $"updated_at {Tz} NO",
            ]
        },
        {
            "stock_movements",
            [
                "id uuid NO", "variant_id uuid NO", "delta integer NO", "reason text NO", "note text YES", "reference_id uuid YES",
                "admin_user_id uuid YES", "stock_after integer NO", $"created_at {Tz} NO", "idempotency_key uuid YES",
            ]
        },
        { "product_images", ["product_id uuid NO", "image_id uuid NO", "sort_order integer NO"] },
        {
            "images",
            [
                "id uuid NO", "source_content_type text NO", "source_byte_length integer NO", "sha256 bytea NO", "original_width integer NO",
                "original_height integer NO", "created_by_admin_id uuid YES", $"created_at {Tz} NO",
            ]
        },
        {
            "image_renditions",
            ["image_id uuid NO", "size text NO", "width integer NO", "height integer NO", "byte_length integer NO", "data bytea NO", $"created_at {Tz} NO"]
        },
    };

    [Theory]
    [MemberData(nameof(ExpectedColumns))]
    public async Task CatalogTable_HasDocumentedColumns(string table, string[] expected)
    {
        var columns = await factory.QueryAsync(
            $"""
            SELECT column_name || ' ' || data_type || ' ' || is_nullable FROM information_schema.columns
            WHERE table_schema = 'catalog' AND table_name = '{table}'
            """,
            r => r.GetString(0));

        columns.ShouldBe(expected, ignoreOrder: true);
    }

    [Fact]
    public async Task Defaults_AndConcurrencyTokens_MatchDesign()
    {
        var defaults = (await factory.QueryAsync(
            "SELECT column_name, column_default FROM information_schema.columns WHERE table_schema = 'catalog' AND table_name = 'product_variants' AND column_default IS NOT NULL",
            r => (r.GetString(0), r.GetString(1)))).ToDictionary(d => d.Item1, d => d.Item2);

        defaults["stock_qty"].ShouldBe("0");
        defaults["low_stock_threshold"].ShouldBe("5");
        defaults["version"].ShouldBe("0");
        (await factory.QueryAsync("SELECT extname FROM pg_extension WHERE extname = 'pg_trgm'", r => r.GetString(0))).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Indexes_MatchDesign()
    {
        var indexes = (await factory.QueryAsync(
            "SELECT indexname, indexdef FROM pg_indexes WHERE schemaname = 'catalog'",
            r => (Name: r.GetString(0), Definition: r.GetString(1))))
            .ToDictionary(i => i.Name, i => i.Definition);

        indexes["ux_categories_slug"].ShouldContain("UNIQUE INDEX");
        indexes["ux_categories_slug"].ShouldEndWith("(slug) WHERE (slug IS NOT NULL)");
        indexes["ix_categories_parent_id_sort_order"].ShouldEndWith("USING btree (parent_id, sort_order)");
        indexes["ix_products_name_normalized_trgm"].ShouldEndWith("USING gin (name_normalized gin_trgm_ops)");
        indexes["ux_product_variants_sku"].ShouldContain("UNIQUE INDEX");
        indexes["ux_product_variants_sku"].ShouldEndWith("(sku)");
        indexes["ux_images_sha256"].ShouldContain("UNIQUE INDEX");
        indexes["ix_stock_movements_variant_id_created_at"].ShouldEndWith("USING btree (variant_id, created_at DESC)");
        indexes["ux_stock_movements_idempotency_key"].ShouldContain("UNIQUE INDEX");
        indexes["ux_stock_movements_idempotency_key"].ShouldEndWith("(idempotency_key) WHERE (idempotency_key IS NOT NULL)");
        indexes.Keys.ShouldContain("pk_product_images");
        indexes["pk_product_images"].ShouldEndWith("(product_id, image_id)");
        indexes["pk_image_renditions"].ShouldEndWith("(image_id, size)");
    }

    [Fact]
    public async Task CheckConstraints_MatchDesign()
    {
        var checks = await factory.QueryAsync(
            """
            SELECT con.conname FROM pg_constraint con JOIN pg_namespace n ON n.oid = con.connamespace
            WHERE n.nspname = 'catalog' AND con.contype = 'c'
            """,
            r => r.GetString(0));

        checks.ShouldBe(
            [
                "ck_images_source_content_type", "ck_image_renditions_size", "ck_product_variants_low_stock_threshold",
                "ck_product_variants_max_per_order", "ck_product_variants_price", "ck_product_variants_sale_dates",
                "ck_product_variants_sale_price", "ck_product_variants_sale_window", "ck_product_variants_stock_qty",
                "ck_stock_movements_delta", "ck_stock_movements_reason",
            ],
            ignoreOrder: true);
    }

    [Fact]
    public async Task ForeignKeys_StayInsideTheCatalogSchema()
    {
        var targets = await factory.QueryAsync(
            """
            SELECT tn.nspname FROM pg_constraint con
            JOIN pg_namespace n ON n.oid = con.connamespace
            JOIN pg_class t ON t.oid = con.confrelid JOIN pg_namespace tn ON tn.oid = t.relnamespace
            WHERE n.nspname = 'catalog' AND con.contype = 'f'
            """,
            r => r.GetString(0));

        targets.Count.ShouldBe(8);
        targets.ShouldAllBe(schema => schema == "catalog");
    }

    /// <summary>P5 A5 AC 8: movements written before, with and without a key keep their values in both directions; only the keys are lost.</summary>
    [Fact]
    public async Task StockKeyMigration_KeepsMovementsAndStock_AndRevertsAndReapplies()
    {
        const string Before = "20261222225913_AddRewardAdjustments";
        await using var db = ZebdaApiFactory.CreateDbContext(await factory.CreateDatabaseAsync("zebda_stock_key"));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Before, Ct);
        var variantId = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO catalog.categories (id, name, sort_order, is_active, created_at, updated_at) VALUES ({variantId}, 'قسم', 0, true, now(), now());
            INSERT INTO catalog.products (id, category_id, name, name_normalized, is_active, created_at, updated_at) VALUES ({variantId}, {variantId}, 'منتج', 'منتج', true, now(), now());
            INSERT INTO catalog.product_variants (id, product_id, name, sku, price, stock_qty, sort_order, is_active, created_at, updated_at)
            VALUES ({variantId}, {variantId}, 'عبوة', 'KEY-1', 100, 12, 0, true, now(), now());
            INSERT INTO catalog.stock_movements (id, variant_id, delta, reason, stock_after, created_at)
            SELECT gen_random_uuid(), {variantId}, 4, 'Restock', n * 4, now() FROM generate_series(1, 3) n;
            """,
            Ct);

        await migrator.MigrateAsync(cancellationToken: Ct);

        db.Database.HasPendingModelChanges().ShouldBeFalse();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO catalog.stock_movements (id, variant_id, delta, reason, stock_after, created_at, idempotency_key)
            SELECT gen_random_uuid(), {variantId}, 1, 'Restock', 12 + n, now(), gen_random_uuid() FROM generate_series(1, 2) n;
            UPDATE catalog.product_variants SET stock_qty = 14 WHERE id = {variantId};
            """,
            Ct);
        await ShouldHoldAsync(keys: 2);
        await migrator.MigrateAsync(Before, Ct);
        await migrator.MigrateAsync(cancellationToken: Ct);
        (await db.Database.GetPendingMigrationsAsync(Ct)).ShouldBeEmpty();
        await ShouldHoldAsync(keys: 0);

        async Task ShouldHoldAsync(int keys)
        {
            var movements = await db.StockMovements.AsNoTracking().OrderBy(m => m.StockAfter).ToListAsync(Ct);
            movements.Select(m => (m.Delta, m.StockAfter)).ShouldBe([(4, 4), (4, 8), (4, 12), (1, 13), (1, 14)]);
            movements.Count(m => m.IdempotencyKey is not null).ShouldBe(keys);
            (await db.ProductVariants.AsNoTracking().Select(v => v.StockQty).SingleAsync(Ct)).ShouldBe(14);
        }
    }

    [Fact]
    public async Task StockCannotGoNegative_EvenThroughRawSql()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.CreateVariantAsync(await admin.CreateProductAsync(await admin.CreateCategoryIdAsync()));

        await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.ExecuteAsync($"UPDATE catalog.product_variants SET stock_qty = -1 WHERE id = '{variantId}'"));
    }
}
