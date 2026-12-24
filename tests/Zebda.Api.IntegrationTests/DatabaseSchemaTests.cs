using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Api.IntegrationTests;

/// <summary>P0 AC 13 / P1 AC 2: P3 AC 2 / P4 AC 2 / P4 Part B AC 2: migrations create exactly the tables of docs/05 §3.1–§3.9.</summary>
[Collection(ApiCollection.Name)]
public class DatabaseSchemaTests(ZebdaApiFactory factory)
{
    [Fact]
    public async Task Database_ContainsOnlyTheDocumentedModuleTables_PlusHangfireSchema()
    {
        var tables = await factory.QueryAsync(
            """
            SELECT table_schema || '.' || table_name FROM information_schema.tables
            WHERE table_schema NOT IN ('pg_catalog', 'information_schema', 'hangfire')
            """,
            r => r.GetString(0));

        tables.ShouldBe(
            [
                "platform.outbox_messages", "platform.idempotency_keys", "platform.audit_logs", "platform.__ef_migrations_history",
                "identity.customers", "identity.customer_addresses", "identity.otp_challenges", "identity.refresh_tokens",
                "identity.customer_devices", "identity.admin_users", "identity.admin_roles", "identity.admin_role_permissions",
                "identity.admin_user_roles", "identity.admin_refresh_tokens",
                "catalog.categories", "catalog.products", "catalog.product_variants", "catalog.stock_movements", "catalog.product_images",
                "catalog.images", "catalog.image_renditions",
                "platform.app_settings",
                "cart.carts", "cart.cart_items",
                "pricing.promotions", "pricing.promo_codes", "pricing.promo_code_redemptions",
                "ordering.orders", "ordering.order_items", "ordering.order_discounts", "ordering.order_status_history",
                "notifications.notifications",
                "rewards.reward_ledger", "rewards.reward_spend_allocations", "rewards.reward_balances",
                "gamification.campaigns", "gamification.group_orders", "gamification.group_order_members", "gamification.group_order_items",
                "gamification.campaign_rewards", "gamification.gamification_events",
            ],
            ignoreOrder: true);

        var schemas = await factory.QueryAsync(
            "SELECT nspname FROM pg_namespace WHERE nspname NOT LIKE 'pg\\_%' AND nspname <> 'information_schema'",
            r => r.GetString(0));

        schemas.ShouldContain("platform");
        schemas.ShouldContain("identity");
        schemas.ShouldContain("hangfire");
        schemas.ShouldContain("catalog");
        schemas.ShouldContain("cart");
        schemas.ShouldContain("pricing");
        schemas.ShouldContain("ordering");
        schemas.ShouldContain("notifications");
        schemas.ShouldContain("rewards");
        schemas.ShouldContain("gamification");
        schemas.Except(["platform", "identity", "catalog", "cart", "pricing", "ordering", "notifications", "rewards", "gamification", "hangfire", "public"]).ShouldBeEmpty();
    }

    public static TheoryData<string, string[]> ExpectedColumns => new()
    {
        {
            "outbox_messages",
            [
                "id uuid NO", "type text NO", "payload jsonb NO", "occurred_at timestamp with time zone NO",
                "processed_at timestamp with time zone YES", "attempts integer NO", "last_error text YES",
                "next_attempt_at timestamp with time zone YES",
            ]
        },
        {
            "idempotency_keys",
            [
                "scope text NO", "key text NO", "request_hash text NO", "response_status integer YES", "response_body jsonb YES",
                "created_at timestamp with time zone NO", "expires_at timestamp with time zone NO",
            ]
        },
        {
            "app_settings",
            [
                "key text NO", "value jsonb NO", "updated_by_admin_id uuid NO", "updated_at timestamp with time zone NO",
            ]
        },
        {
            "audit_logs",
            [
                "id uuid NO", "admin_user_id uuid NO", "action text NO", "entity_type text NO", "entity_id text NO",
                "before jsonb YES", "after jsonb YES", "ip text YES", "user_agent text YES", "created_at timestamp with time zone NO",
            ]
        },
    };

    [Theory]
    [MemberData(nameof(ExpectedColumns))]
    public async Task PlatformTable_HasDocumentedColumns(string table, string[] expected)
    {
        var columns = await factory.QueryAsync(
            $"""
            SELECT column_name || ' ' || data_type || ' ' || is_nullable FROM information_schema.columns
            WHERE table_schema = 'platform' AND table_name = '{table}'
            """,
            r => r.GetString(0));

        columns.ShouldBe(expected, ignoreOrder: true);
    }

    [Fact]
    public async Task OutboxAttempts_DefaultsToZero()
    {
        var defaults = await factory.QueryAsync(
            "SELECT column_default FROM information_schema.columns WHERE table_schema = 'platform' AND table_name = 'outbox_messages' AND column_name = 'attempts'",
            r => r.GetString(0));

        defaults.Single().ShouldBe("0");
    }

    [Fact]
    public async Task PlatformIndexes_MatchDesign()
    {
        var indexes = (await factory.QueryAsync(
            "SELECT indexname, indexdef FROM pg_indexes WHERE schemaname = 'platform' AND tablename <> '__ef_migrations_history'",
            r => (Name: r.GetString(0), Definition: r.GetString(1))))
            .ToDictionary(i => i.Name, i => i.Definition);

        indexes.Keys.ShouldBe(
            [
                "pk_outbox_messages", "ix_outbox_messages_unprocessed",
                "pk_idempotency_keys", "ix_idempotency_keys_expires_at",
                "pk_audit_logs", "ix_audit_logs_entity_type_entity_id", "ix_audit_logs_admin_user_id_created_at",
                "pk_app_settings",
            ],
            ignoreOrder: true);

        indexes["pk_outbox_messages"].ShouldContain("UNIQUE INDEX pk_outbox_messages ON platform.outbox_messages USING btree (id)");
        indexes["ix_outbox_messages_unprocessed"].ShouldEndWith("USING btree (occurred_at) WHERE (processed_at IS NULL)");
        indexes["pk_idempotency_keys"].ShouldEndWith("USING btree (scope, key)");
        indexes["ix_idempotency_keys_expires_at"].ShouldEndWith("USING btree (expires_at)");
        indexes["pk_audit_logs"].ShouldEndWith("USING btree (id)");
        indexes["ix_audit_logs_entity_type_entity_id"].ShouldEndWith("USING btree (entity_type, entity_id)");
        indexes["ix_audit_logs_admin_user_id_created_at"].ShouldEndWith("USING btree (admin_user_id, created_at DESC)");
    }

    [Fact]
    public void EveryEntityInTheModel_HasAnExplicitModuleSchema()
    {
        var options = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(options, "Host=localhost;Database=model_only");
        using var context = new ZebdaDbContext(options.Options);

        var entityTypes = context.Model.GetEntityTypes().ToList();

        entityTypes.ShouldNotBeEmpty();
        entityTypes.ShouldAllBe(e => e.GetSchema() != null && Schemas.All.Contains(e.GetSchema()!));
    }

    [Fact]
    public async Task MigrationsHistory_LivesInPlatformSchema()
    {
        var migrations = await factory.QueryAsync("SELECT migration_id FROM platform.__ef_migrations_history", r => r.GetString(0));

        migrations.Count.ShouldBe(14);
        migrations.ShouldContain(m => m.EndsWith("_InitialPlatform", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddIdentity", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddCatalog", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddCartAndPricing", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddOrdering", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddNotifications", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddCustomerPasswordAndVerification", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddRewards", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddOutboxRetrySchedule", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddRewardRestore", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddRewardAdjustments", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddStockAdjustmentKey", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddCampaigns", StringComparison.Ordinal));
        migrations.ShouldContain(m => m.EndsWith("_AddGroupOrders", StringComparison.Ordinal));
    }
}
