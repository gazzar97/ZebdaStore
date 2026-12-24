using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B3a AC 16: the AddGroupOrders migration and the five tables of docs/05 §3.6.</summary>
[Collection(ApiCollection.Name)]
public class GroupOrderSchemaTests(ZebdaApiFactory factory)
{
    private const string Previous = "20261223095335_AddCampaigns";
    private const string Tz = "timestamp with time zone";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migration_IsExpandOnly_AndCanBeReverted()
    {
        await using var db = ZebdaApiFactory.CreateDbContext(await factory.CreateDatabaseAsync("zebda_group_orders"));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Previous, Ct);

        await migrator.MigrateAsync(cancellationToken: Ct);
        db.Database.HasPendingModelChanges().ShouldBeFalse();
        (await db.GroupOrders.CountAsync(Ct)).ShouldBe(0);

        await migrator.MigrateAsync(Previous, Ct);
        (await db.Database.SqlQuery<string>($"SELECT tablename::text AS \"Value\" FROM pg_tables WHERE schemaname = 'gamification'").ToListAsync(Ct)).ShouldBe(["campaigns"]);
        await migrator.MigrateAsync(cancellationToken: Ct);
        (await db.Database.GetPendingMigrationsAsync(Ct)).ShouldBeEmpty();
    }

    public static TheoryData<string, string[]> ExpectedColumns => new()
    {
        {
            "group_orders",
            [
                "id uuid NO", "campaign_id uuid NO", "rules_snapshot jsonb NO", "organiser_id uuid NO", "invite_code text NO", "status text NO", $"expires_at {Tz} NO",
                "template_items jsonb YES", "order_id uuid YES", "qualifying_members_at_checkout integer YES", "flagged_suspicious boolean NO false", "flag_reason text YES",
                $"created_at {Tz} NO", $"updated_at {Tz} NO", $"closed_at {Tz} YES", $"items_changed_at {Tz} YES", $"items_notified_at {Tz} YES",
                $"expiring_notified_at {Tz} YES", "close_reason text YES",
            ]
        },
        {
            "group_order_members",
            [
                "id uuid NO", "group_order_id uuid NO", "customer_id uuid NO", "role text NO", "joined_via text NO", "status text NO", "is_new_customer_at_join boolean NO",
                "qualification_status text YES", "disqualification_reason text YES", "join_device_hash text YES", "join_ip text YES", $"joined_at {Tz} NO", $"left_at {Tz} YES",
            ]
        },
        {
            "group_order_items",
            ["group_order_id uuid NO", "member_id uuid NO", "variant_id uuid NO", "quantity integer NO", $"added_at {Tz} NO", $"updated_at {Tz} NO"]
        },
        {
            "campaign_rewards",
            [
                "id uuid NO", "campaign_id uuid NO", "group_order_id uuid YES", "order_id uuid NO", "beneficiary_customer_id uuid NO", "beneficiary_role text NO",
                "reward_kind text NO", "amount bigint NO", "status text NO", "tier_reached integer NO", $"created_at {Tz} NO", $"updated_at {Tz} NO",
            ]
        },
        {
            "gamification_events",
            ["id uuid NO", "campaign_id uuid YES", "group_order_id uuid YES", "customer_id uuid YES", "type text NO", "data jsonb NO", $"created_at {Tz} NO"]
        },
    };

    [Theory]
    [MemberData(nameof(ExpectedColumns))]
    public async Task Table_HasTheDocumentedColumns(string table, string[] expected) =>
        (await factory.QueryAsync(
            $"""
            SELECT column_name || ' ' || data_type || ' ' || is_nullable || coalesce(' ' || column_default, '') FROM information_schema.columns
            WHERE table_schema = 'gamification' AND table_name = '{table}'
            """,
            r => r.GetString(0))).ShouldBe(expected, ignoreOrder: true);

    [Fact]
    public async Task Indexes_AreTheDocumentedOnes()
    {
        var indexes = await factory.QueryAsync(
            """
            SELECT indexname || ': ' || CASE WHEN indexdef LIKE 'CREATE UNIQUE%' THEN 'unique ' ELSE '' END || substring(indexdef FROM 'USING btree (.*)$')
            FROM pg_indexes WHERE schemaname = 'gamification' AND tablename <> 'campaigns'
            """,
            r => r.GetString(0));

        indexes.ShouldBe(
            [
                "pk_group_orders: unique (id)",
                "ux_group_orders_invite_code: unique (invite_code)",
                "ix_group_orders_status_expires_at: (status, expires_at)",
                "ix_group_orders_organiser_id_created_at: (organiser_id, created_at)",
                "ux_group_orders_open_organiser_campaign: unique (organiser_id, campaign_id) WHERE (status = 'Open'::text)",
                "ux_group_orders_order_id: unique (order_id) WHERE (order_id IS NOT NULL)",
                "ix_group_orders_campaign_id: (campaign_id)", // EF adds it for the foreign key; 05 does not list it
                "pk_group_order_members: unique (id)",
                "ux_group_order_members_group_customer: unique (group_order_id, customer_id)",
                "ix_group_order_members_customer_id_status: (customer_id, status)",
                "ix_group_order_members_join_ip_joined_at: (join_ip, joined_at)",
                "pk_group_order_items: unique (member_id, variant_id)",
                "ix_group_order_items_group_order_id: (group_order_id)",
                "pk_campaign_rewards: unique (id)",
                "ux_campaign_rewards_group_beneficiary: unique (group_order_id, beneficiary_customer_id, beneficiary_role)",
                "ix_campaign_rewards_order_id: (order_id)",
                "ix_campaign_rewards_campaign_id_status: (campaign_id, status)",
                "pk_gamification_events: unique (id)",
                "ix_gamification_events_campaign_id_created_at: (campaign_id, created_at)",
            ],
            ignoreOrder: true);
    }

    [Fact]
    public async Task ForeignKeys_StayInTheSchema() =>
        (await factory.QueryAsync(
            """
            SELECT c.conrelid::regclass::text || '.' || a.attname || ' -> ' || c.confrelid::regclass::text || ' ' || c.confdeltype::text
            FROM pg_constraint c JOIN pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = c.conkey[1]
            WHERE c.contype = 'f' AND (c.conrelid::regclass::text LIKE 'gamification.%' OR c.confrelid::regclass::text LIKE 'gamification.%')
            """,
            r => r.GetString(0))).ShouldBe(
            [
                "gamification.group_orders.campaign_id -> gamification.campaigns r",
                "gamification.group_order_members.group_order_id -> gamification.group_orders c",
                "gamification.group_order_items.group_order_id -> gamification.group_orders c",
                "gamification.group_order_items.member_id -> gamification.group_order_members c",
                "gamification.campaign_rewards.campaign_id -> gamification.campaigns r",
                "gamification.campaign_rewards.group_order_id -> gamification.group_orders r",
            ],
            ignoreOrder: true);

    /// <summary>Every CHECK refuses a row; <see cref="EveryCheck_HasARefusedRow"/> shows that none is missing.</summary>
    public static TheoryData<string, string, string> RefusedRows => new()
    {
        { "group_orders", "status = 'Closed', closed_at = now()", "ck_group_orders_status" },
        { "group_orders", "expires_at = created_at", "ck_group_orders_expires_at" },
        { "group_orders", "status = 'CheckedOut', closed_at = now()", "ck_group_orders_order_id" },
        { "group_orders", "order_id = gen_random_uuid()", "ck_group_orders_order_id" },
        { "group_orders", "status = 'Expired'", "ck_group_orders_closed_at" },
        { "group_orders", "closed_at = now()", "ck_group_orders_closed_at" },
        { "group_order_members", "role = 'Admin'", "ck_group_order_members_role" },
        { "group_order_members", "joined_via = 'Phone'", "ck_group_order_members_joined_via" },
        { "group_order_members", "status = 'Gone', left_at = now()", "ck_group_order_members_status" },
        { "group_order_members", "qualification_status = 'Maybe'", "ck_group_order_members_qualification_status" },
        { "group_order_members", "qualification_status = 'NotQualified', disqualification_reason = 'CustomerBlocked'", "ck_group_order_members_disqualification_reason" },
        { "group_order_members", "qualification_status = 'NotQualified'", "ck_group_order_members_reason_set" },
        { "group_order_members", "qualification_status = 'Qualified', disqualification_reason = 'AccountInactive'", "ck_group_order_members_reason_set" },
        { "group_order_members", "disqualification_reason = 'AccountInactive'", "ck_group_order_members_reason_set" },
        { "group_order_members", "left_at = now()", "ck_group_order_members_left_at" },
        { "group_order_members", "status = 'Left'", "ck_group_order_members_left_at" },
        { "group_order_items", "quantity = 0", "ck_group_order_items_quantity" },
        { "group_order_items", "quantity = 1000", "ck_group_order_items_quantity" },
        { "campaign_rewards", "beneficiary_role = 'Member'", "ck_campaign_rewards_beneficiary_role" },
        { "campaign_rewards", "reward_kind = 'Cash'", "ck_campaign_rewards_reward_kind" },
        { "campaign_rewards", "amount = 0", "ck_campaign_rewards_amount" },
        { "campaign_rewards", "status = 'Open'", "ck_campaign_rewards_status" },
        { "campaign_rewards", "tier_reached = -1", "ck_campaign_rewards_tier_reached" },
        { "gamification_events", "type = 'Something'", "ck_gamification_events_type" },
    };

    [Theory]
    [MemberData(nameof(RefusedRows))]
    public async Task Checks_RefuseInvalidRows(string table, string change, string constraint)
    {
        var groupId = await InsertAsync();
        var key = table == "group_orders" ? "id" : "group_order_id";

        var ex = await Should.ThrowAsync<PostgresException>(() => factory.ExecuteAsync($"UPDATE gamification.{table} SET {change} WHERE {key} = '{groupId}'"));

        ex.ConstraintName.ShouldBe(constraint);
    }

    [Fact]
    public async Task EveryCheck_HasARefusedRow() =>
        (await factory.QueryAsync(
            """
            SELECT conname::text FROM pg_constraint
            WHERE contype = 'c' AND connamespace = 'gamification'::regnamespace AND conrelid <> 'gamification.campaigns'::regclass
            """,
            r => r.GetString(0))).ShouldBe(RefusedRows.Select(r => r.Data.Item3).Distinct(), ignoreOrder: true);

    /// <summary>B4 is the first writer of these values; they must fit already.</summary>
    [Fact]
    public async Task ACheckedOutGroup_CanBeStoredAndRead()
    {
        var groupId = await InsertAsync();
        await factory.ExecuteAsync(
            $"""
            UPDATE gamification.group_orders SET status = 'CheckedOut', closed_at = now(), order_id = gen_random_uuid(),
                template_items = '{"[{\"variantId\": \"0193b000-0000-7000-8000-000000000001\", \"quantity\": 2}]"}' WHERE id = '{groupId}';
            UPDATE gamification.group_order_members SET qualification_status = 'NotQualified', disqualification_reason = 'AccountInactive' WHERE group_order_id = '{groupId}'
            """);

        var group = await factory.LoadGroupAsync(groupId);

        group.TemplateItems.ShouldBe([new TemplateItem(new Guid("0193b000-0000-7000-8000-000000000001"), 2)]);
        group.Members[0].DisqualificationReason.ShouldBe(Zebda.Domain.Gamification.Evaluation.DisqualificationReason.AccountInactive);
        await using var db = factory.CreateDbContext();
        (await db.CampaignRewards.AsNoTracking().SingleAsync(r => r.GroupOrderId == groupId, Ct)).RewardKind.ShouldBe(RewardKind.Credit);

        foreach (var broken in new[] { "[{\"variantId\": \"0193b000-0000-7000-8000-000000000001\"}]", "[{\"variantId\": \"0193b000-0000-7000-8000-000000000001\", \"quantity\": 2, \"extra\": 1}]" })
        {
            await factory.ExecuteAsync($"UPDATE gamification.group_orders SET template_items = '{broken}' WHERE id = '{groupId}'");
            await Should.ThrowAsync<System.Text.Json.JsonException>(() => factory.LoadGroupAsync(groupId));
        }
    }

    [Fact]
    public async Task OneOpenGroup_PerOrganiserAndCampaign()
    {
        var groupId = await InsertAsync();
        var copy = $"""
            INSERT INTO gamification.group_orders (id, campaign_id, rules_snapshot, organiser_id, invite_code, status, expires_at, created_at, updated_at)
            SELECT gen_random_uuid(), campaign_id, rules_snapshot, organiser_id, left(md5(random()::text), 8), 'Open', expires_at, created_at, updated_at
            FROM gamification.group_orders WHERE id = '{groupId}'
            """;

        (await Should.ThrowAsync<PostgresException>(() => factory.ExecuteAsync(copy))).ConstraintName.ShouldBe("ux_group_orders_open_organiser_campaign");
        await factory.ExecuteAsync($"UPDATE gamification.group_orders SET status = 'Expired', closed_at = now() WHERE id = '{groupId}'");
        await factory.ExecuteAsync(copy);
    }

    /// <summary>One row in each table, connected; returns the id of the group.</summary>
    private async Task<Guid> InsertAsync()
    {
        var (campaign, group, member) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        await factory.ExecuteAsync(
            $"""
            INSERT INTO gamification.campaigns
                (id, type, name, title, description, status, starts_at, ends_at, priority, rules, rules_version, created_by_admin_id, created_at, updated_at)
            VALUES ('{campaign}', 'GroupOrder', 'حملة', 'عنوان', '', 'Ended', now(), now() + interval '1 day', 0, '{CampaignTestHelpers.ExampleRules}', 1, gen_random_uuid(), now(), now());
            INSERT INTO gamification.group_orders (id, campaign_id, rules_snapshot, organiser_id, invite_code, status, expires_at, created_at, updated_at)
            VALUES ('{group}', '{campaign}', '{CampaignTestHelpers.ExampleRules}', gen_random_uuid(), '{group.ToString("N")[^8..]}', 'Open', now() + interval '1 hour', now(), now());
            INSERT INTO gamification.group_order_members (id, group_order_id, customer_id, role, joined_via, status, is_new_customer_at_join, joined_at)
            VALUES ('{member}', '{group}', gen_random_uuid(), 'Organiser', 'App', 'Active', true, now());
            INSERT INTO gamification.group_order_items (group_order_id, member_id, variant_id, quantity, added_at, updated_at)
            VALUES ('{group}', '{member}', gen_random_uuid(), 1, now(), now());
            INSERT INTO gamification.campaign_rewards
                (id, campaign_id, group_order_id, order_id, beneficiary_customer_id, beneficiary_role, reward_kind, amount, status, tier_reached, created_at, updated_at)
            VALUES (gen_random_uuid(), '{campaign}', '{group}', gen_random_uuid(), gen_random_uuid(), 'Invitee', 'Credit', 2000, 'Pending', 0, now(), now());
            INSERT INTO gamification.gamification_events (id, group_order_id, type, data, created_at)
            VALUES (gen_random_uuid(), '{group}', 'GroupCreated', '{"{}"}', now())
            """);
        return group;
    }
}
