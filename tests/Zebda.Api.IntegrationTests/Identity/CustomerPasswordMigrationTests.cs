using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AUTH (D-055) AC 1: <c>AddCustomerPasswordAndVerification</c> backfills existing customers, adds the CHECKs and reverts cleanly.</summary>
[Collection(ApiCollection.Name)]
public class CustomerPasswordMigrationTests(ZebdaApiFactory factory)
{
    private const string Previous = "20261212095427_AddCartAndPricing";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migration_BackfillsVerification_AddsChecks_AndDownRemovesTheColumns()
    {
        var connectionString = await factory.CreateDatabaseAsync("zebda_customer_password_migration");
        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Previous, Ct);

        var active = Guid.CreateVersion7();
        var pending = Guid.CreateVersion7();
        var deleted = Guid.CreateVersion7();
        await ExecuteAsync(
            connectionString,
            $"""
            INSERT INTO identity.customers (id, phone_e164, full_name, status, signup_channel, created_at, updated_at, deletion_requested_at) VALUES
            ('{active}', '+201001110001', 'أحمد', 'Active', 'App', '2026-12-01T08:00:00Z', '2026-12-02T08:00:00Z', NULL),
            ('{pending}', '+201001110002', NULL, 'PendingDeletion', 'Web', '2026-12-03T09:30:00Z', '2026-12-04T08:00:00Z', '2026-12-04T08:00:00Z'),
            ('{deleted}', 'deleted:{deleted}', 'عميل محذوف', 'Deleted', 'App', '2026-11-01T10:15:00Z', '2026-12-05T08:00:00Z', '2026-11-02T08:00:00Z');
            """);

        await migrator.MigrateAsync(cancellationToken: Ct);

        var rows = await QueryAsync(
            connectionString,
            """
            SELECT id, is_verified, verified_at = created_at, password_hash IS NULL, password_set_at IS NULL, lockout_until IS NULL, failed_login_count
            FROM identity.customers
            """,
            r => (Id: r.GetGuid(0), Verified: r.GetBoolean(1), VerifiedAtIsCreatedAt: r.GetBoolean(2), NoHash: r.GetBoolean(3),
                NoSetAt: r.GetBoolean(4), NoLockout: r.GetBoolean(5), Count: r.GetInt32(6)));
        rows.Select(r => r.Id).ShouldBe([active, pending, deleted], ignoreOrder: true);
        rows.ShouldAllBe(r => r.Verified && r.VerifiedAtIsCreatedAt && r.NoHash && r.NoSetAt && r.NoLockout && r.Count == 0);

        var checks = await QueryAsync(
            connectionString,
            "SELECT conname FROM pg_constraint WHERE conrelid = 'identity.customers'::regclass AND contype = 'c'",
            r => r.GetString(0));
        checks.ShouldContain("ck_customers_verified");
        checks.ShouldContain("ck_customers_password_set");

        // The CHECKs hold: verified without a time, or a hash without a time, are rejected.
        await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(connectionString, $"UPDATE identity.customers SET verified_at = NULL WHERE id = '{active}'"));
        await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(connectionString, $"UPDATE identity.customers SET password_hash = 'h' WHERE id = '{active}'"));

        db.Database.HasPendingModelChanges().ShouldBeFalse();

        // Down drops the constraints and the columns again.
        await migrator.MigrateAsync(Previous, Ct);
        var columns = await QueryAsync(
            connectionString,
            """
            SELECT column_name FROM information_schema.columns
            WHERE table_schema = 'identity' AND table_name = 'customers'
              AND column_name IN ('is_verified', 'verified_at', 'password_hash', 'password_set_at', 'failed_login_count', 'lockout_until')
            """,
            r => r.GetString(0));
        columns.ShouldBeEmpty();
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private static async Task<List<T>> QueryAsync<T>(string connectionString, string sql, Func<NpgsqlDataReader, T> map)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var rows = new List<T>();
        while (await reader.ReadAsync(Ct))
        {
            rows.Add(map(reader));
        }

        return rows;
    }
}
