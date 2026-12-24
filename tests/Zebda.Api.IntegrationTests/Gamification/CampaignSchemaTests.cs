using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B1 AC 14: the AddCampaigns migration and the table of docs/05 §3.6; stored rules are read strictly.</summary>
[Collection(ApiCollection.Name)]
public class CampaignSchemaTests(ZebdaApiFactory factory)
{
    private const string Previous = "20261223052205_AddStockAdjustmentKey";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("zebda_campaigns_empty", null)]
    [InlineData("zebda_campaigns_upgrade", Previous)]
    public async Task Migration_Applies_RevertsAndReapplies(string database, string? from)
    {
        await using var db = ZebdaApiFactory.CreateDbContext(await factory.CreateDatabaseAsync(database));
        var migrator = db.GetService<IMigrator>();
        if (from is not null)
        {
            await migrator.MigrateAsync(from, Ct);
        }

        await migrator.MigrateAsync(cancellationToken: Ct);
        await ShouldBeCurrentAsync();
        await migrator.MigrateAsync(Previous, Ct);
        (await db.Database.GetPendingMigrationsAsync(Ct)).First().ShouldEndWith("_AddCampaigns");
        (await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_tables WHERE schemaname = 'gamification'").SingleAsync(Ct)).ShouldBe(0);
        await migrator.MigrateAsync(cancellationToken: Ct);
        await ShouldBeCurrentAsync();

        async Task ShouldBeCurrentAsync()
        {
            (await db.Database.GetPendingMigrationsAsync(Ct)).ShouldBeEmpty();
            (await db.Database.GetAppliedMigrationsAsync(Ct)).Count().ShouldBe(14);
            db.Database.HasPendingModelChanges().ShouldBeFalse();
            (await db.Campaigns.CountAsync(Ct)).ShouldBe(0);
        }
    }

    [Fact]
    public async Task Table_HasTheDocumentedColumnsDefaultsAndIndexes()
    {
        const string Tz = "timestamp with time zone";
        var columns = await factory.QueryAsync(
            """
            SELECT column_name || ' ' || data_type || ' ' || is_nullable || coalesce(' ' || column_default, '') FROM information_schema.columns
            WHERE table_schema = 'gamification' AND table_name = 'campaigns'
            """,
            r => r.GetString(0));
        columns.ShouldBe(
            [
                "id uuid NO", "type text NO", "name text NO", "title text NO", "description text NO", "banner_image_id uuid YES", "status text NO",
                $"starts_at {Tz} NO", $"ends_at {Tz} NO", "priority integer NO", "rules jsonb NO", "rules_version integer NO", "budget_limit bigint YES",
                "reward_cost_committed bigint NO 0", "paused_by_budget boolean NO false", "created_by_admin_id uuid NO", $"created_at {Tz} NO", $"updated_at {Tz} NO",
            ],
            ignoreOrder: true);

        (await factory.QueryAsync("SELECT indexname FROM pg_indexes WHERE schemaname = 'gamification' AND tablename = 'campaigns'", r => r.GetString(0)))
            .ShouldBe(["pk_campaigns", "ix_campaigns_status"], ignoreOrder: true);
    }

    [Theory]
    [InlineData("type", "'Referral'", "ck_campaigns_type")]
    [InlineData("status", "'Live'", "ck_campaigns_status")]
    [InlineData("ends_at", "starts_at", "ck_campaigns_window")]
    [InlineData("priority", "-1", "ck_campaigns_priority")]
    [InlineData("priority", "1001", "ck_campaigns_priority")]
    [InlineData("budget_limit", "0", "ck_campaigns_budget_limit")]
    [InlineData("reward_cost_committed", "-1", "ck_campaigns_reward_cost_committed")]
    [InlineData("paused_by_budget", "true", "ck_campaigns_paused_by_budget")]
    public async Task Checks_RejectInvalidRows(string column, string value, string constraint)
    {
        var id = await InsertAsync();

        var ex = await Should.ThrowAsync<PostgresException>(() => factory.ExecuteAsync($"UPDATE gamification.campaigns SET {column} = {value} WHERE id = '{id}'"));

        ex.ConstraintName.ShouldBe(constraint);
    }

    /// <summary>JSON rule 5: a row from a newer version of the code throws; nothing is guessed.</summary>
    [Theory]
    [InlineData("rules || '{\"extra\": 1}'")]
    [InlineData("rules - 'stackable'")]
    public async Task StoredRules_ThatTheCodeDoesNotKnow_AreNotGuessed(string change)
    {
        var id = await InsertAsync();
        await using (var db = factory.CreateDbContext())
        {
            (await db.Campaigns.AsNoTracking().SingleAsync(c => c.Id == id, Ct)).Rules.OrganiserReward.Tiers.Count.ShouldBe(3);
        }

        await factory.ExecuteAsync($"UPDATE gamification.campaigns SET rules = {change} WHERE id = '{id}'");

        await using var other = factory.CreateDbContext();
        await Should.ThrowAsync<System.Text.Json.JsonException>(() => other.Campaigns.AsNoTracking().SingleAsync(c => c.Id == id, Ct));
        await factory.ExecuteAsync($"DELETE FROM gamification.campaigns WHERE id = '{id}'");
    }

    private async Task<Guid> InsertAsync()
    {
        var id = Guid.CreateVersion7();
        await factory.ExecuteAsync(
            $"""
            INSERT INTO gamification.campaigns
                (id, type, name, title, description, status, starts_at, ends_at, priority, rules, rules_version, created_by_admin_id, created_at, updated_at)
            VALUES ('{id}', 'GroupOrder', 'حملة', 'عنوان', '', 'Draft', now(), now() + interval '1 day', 0, '{CampaignTestHelpers.ExampleRules}', 1, gen_random_uuid(), now(), now())
            """);
        return id;
    }
}
