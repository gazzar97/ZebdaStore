using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Rewards;

/// <summary>P5 A1 AC 1, A3a AC 8 and A4a AC 12: the three rewards migrations and the schema of docs/05 §3.7.</summary>
[Collection(ApiCollection.Name)]
public class RewardsSchemaTests(ZebdaApiFactory factory)
{
    private const string Tz = "timestamp with time zone";
    private const string Previous = "20261216135246_AddCustomerPasswordAndVerification";
    private const string BeforeRestore = "20261222183348_AddOutboxRetrySchedule";
    private const string BeforeAdjustments = "20261222201302_AddRewardRestore";

    private const string Addition = "'Adjustment', 5, 'Available', 5, 'Admin', 'x'";
    private const string Deduction = "'Adjustment', -5, 'Available', NULL, 'Admin', 'x'";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string, string[]> ExpectedColumns => new()
    {
        {
            "reward_ledger",
            [
                "id uuid NO", "customer_id uuid NO", "entry_type text NO", "amount bigint NO", "state text NO", $"available_at {Tz} YES",
                $"expires_at {Tz} YES", "remaining_amount bigint YES", "source_type text NO", "source_id uuid NO", "origin_entry_id uuid YES", "reason text YES",
                "created_by_admin_id uuid YES", $"created_at {Tz} NO",
            ]
        },
        { "reward_spend_allocations", ["spend_entry_id uuid NO", "lot_entry_id uuid NO", "amount bigint NO"] },
        { "reward_balances", ["customer_id uuid NO", "available bigint NO", "pending bigint NO", $"updated_at {Tz} NO"] },
    };

    [Theory]
    [InlineData("zebda_rewards_empty", null)]
    [InlineData("zebda_rewards_upgrade", Previous)]
    public async Task Migration_Applies_AndRevertsAndReapplies(string database, string? from)
    {
        await using var db = ZebdaApiFactory.CreateDbContext(await factory.CreateDatabaseAsync(database));
        var migrator = db.GetService<IMigrator>();
        if (from is not null)
        {
            await migrator.MigrateAsync(from, Ct);
        }

        await migrator.MigrateAsync(cancellationToken: Ct);

        (await db.Database.GetPendingMigrationsAsync(Ct)).ShouldBeEmpty();
        db.Database.HasPendingModelChanges().ShouldBeFalse();
        (await db.RewardLedger.CountAsync(Ct) + await db.RewardSpendAllocations.CountAsync(Ct) + await db.RewardBalances.CountAsync(Ct)).ShouldBe(0);

        await migrator.MigrateAsync(Previous, Ct);
        await migrator.MigrateAsync(cancellationToken: Ct);
    }

    [Fact]
    public Task RestoreMigration_KeepsExistingRows_AndRevertsAndReapplies() => MigrateFromAsync(BeforeRestore, "zebda_rewards_restore");

    [Fact]
    public Task AdjustmentsMigration_KeepsExistingRows_AndRevertsAndReapplies() => MigrateFromAsync(BeforeAdjustments, "zebda_rewards_adjustments");

    /// <summary>With an <c>Earned</c> and a <c>Spent</c> row written before the migrations after <paramref name="from"/>.</summary>
    private async Task MigrateFromAsync(string from, string database)
    {
        await using var db = ZebdaApiFactory.CreateDbContext(await factory.CreateDatabaseAsync(database));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(from, Ct);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO rewards.reward_balances VALUES (gen_random_uuid(), 600, 0, now());
            INSERT INTO rewards.reward_ledger (id, customer_id, entry_type, amount, state, available_at, expires_at, remaining_amount, source_type, source_id, created_at)
            SELECT gen_random_uuid(), customer_id, 'Earned', 1000, 'Available', now(), now() + interval '90 days', 600, 'CampaignReward', gen_random_uuid(), now()
            FROM rewards.reward_balances;
            INSERT INTO rewards.reward_ledger (id, customer_id, entry_type, amount, state, available_at, source_type, source_id, created_at)
            SELECT gen_random_uuid(), customer_id, 'Spent', -400, 'Available', now(), 'Order', gen_random_uuid(), now() FROM rewards.reward_balances;
            INSERT INTO rewards.reward_spend_allocations
            SELECT s.id, l.id, 400 FROM rewards.reward_ledger s, rewards.reward_ledger l WHERE s.entry_type = 'Spent' AND l.entry_type = 'Earned';
            """,
            Ct);

        await migrator.MigrateAsync(cancellationToken: Ct);

        db.Database.HasPendingModelChanges().ShouldBeFalse();
        await ShouldHaveTheRowsAsync();
        await migrator.MigrateAsync(from, Ct);
        await migrator.MigrateAsync(cancellationToken: Ct);
        (await db.Database.GetPendingMigrationsAsync(Ct)).ShouldBeEmpty();
        await ShouldHaveTheRowsAsync();

        async Task ShouldHaveTheRowsAsync()
        {
            (await db.RewardLedger.AsNoTracking().OrderBy(e => e.Amount).Select(e => new { e.Amount, e.RemainingAmount, e.OriginEntryId }).ToListAsync(Ct))
                .Select(e => (e.Amount, e.RemainingAmount, e.OriginEntryId)).ShouldBe([(-400, null, null), (1000, 600, null)]);
            (await db.RewardSpendAllocations.CountAsync(Ct)).ShouldBe(1);
        }
    }

    [Theory]
    [MemberData(nameof(ExpectedColumns))]
    public async Task Table_HasDocumentedColumns(string table, string[] expected)
    {
        var columns = await factory.QueryAsync(
            $"""
            SELECT column_name || ' ' || data_type || ' ' || is_nullable FROM information_schema.columns
            WHERE table_schema = 'rewards' AND table_name = '{table}'
            """,
            r => r.GetString(0));

        columns.ShouldBe(expected, ignoreOrder: true);
    }

    [Fact]
    public async Task Indexes_MatchDesign()
    {
        var indexes = (await factory.QueryAsync(
            "SELECT indexname, indexdef FROM pg_indexes WHERE schemaname = 'rewards'",
            r => (Name: r.GetString(0), Definition: r.GetString(1))))
            .ToDictionary(i => i.Name, i => i.Definition);

        indexes.Keys.ShouldBe(
            [
                "pk_reward_ledger", "ix_reward_ledger_customer_id_created_at_id", "ux_reward_ledger_source", "ix_reward_ledger_open_lots",
                "ix_reward_ledger_open_lots_expiry", "ux_reward_ledger_restored", "ix_reward_ledger_origin",
                "pk_reward_spend_allocations", "ix_reward_spend_allocations_lot_entry_id", "pk_reward_balances",
            ],
            ignoreOrder: true);
        indexes["ix_reward_ledger_customer_id_created_at_id"].ShouldEndWith("USING btree (customer_id, created_at DESC, id DESC)");
        indexes["ux_reward_ledger_source"].ShouldContain("UNIQUE INDEX");
        indexes["ux_reward_ledger_source"].ShouldEndWith(
            "USING btree (source_type, source_id, entry_type) WHERE (entry_type = ANY (ARRAY['Earned'::text, 'Spent'::text, 'Reversed'::text, 'Adjustment'::text]))");
        indexes["ux_reward_ledger_restored"].ShouldContain("UNIQUE INDEX");
        indexes["ux_reward_ledger_restored"].ShouldEndWith("USING btree (source_id, origin_entry_id) WHERE (entry_type = 'SpendReversed'::text)");
        indexes["ix_reward_ledger_origin"].ShouldEndWith("USING btree (origin_entry_id) WHERE (origin_entry_id IS NOT NULL)");
        indexes["ix_reward_ledger_open_lots"].ShouldEndWith("USING btree (customer_id, expires_at) WHERE (remaining_amount > 0)");
        indexes["ix_reward_ledger_open_lots_expiry"].ShouldEndWith("USING btree (expires_at) WHERE (remaining_amount > 0)");
        indexes["pk_reward_spend_allocations"].ShouldEndWith("USING btree (spend_entry_id, lot_entry_id)");
        indexes["pk_reward_balances"].ShouldEndWith("USING btree (customer_id)");
    }

    [Fact]
    public async Task ForeignKeys_StayInsideTheRewardsSchema()
    {
        var keys = await factory.QueryAsync(
            """
            SELECT conrelid::regclass::text || '->' || confrelid::regclass::text || ':' || confdeltype::text FROM pg_constraint
            WHERE contype = 'f' AND (connamespace = 'rewards'::regnamespace OR confrelid::regclass::text LIKE 'rewards.%')
            """,
            r => r.GetString(0));

        keys.ShouldBe(
            [
                "rewards.reward_ledger->rewards.reward_ledger:r",
                "rewards.reward_spend_allocations->rewards.reward_ledger:r", "rewards.reward_spend_allocations->rewards.reward_ledger:r",
            ],
            ignoreOrder: true);
    }

    // entry_type, amount, state, remaining_amount, source_type, reason
    [Theory]
    [InlineData("'Earned', 0, 'Pending', NULL, 'CampaignReward', NULL")]
    [InlineData("'Earned', -5, 'Pending', NULL, 'CampaignReward', NULL")]
    [InlineData("'SpendReversed', -5, 'Available', NULL, 'Order', NULL")]
    [InlineData("'Spent', 5, 'Available', NULL, 'Order', NULL")]
    [InlineData("'Reversed', 5, 'Available', NULL, 'CampaignReward', NULL")]
    [InlineData("'Expired', 5, 'Available', NULL, 'LedgerEntry', NULL")]
    [InlineData("'Spent', 0, 'Available', NULL, 'Order', NULL")]
    [InlineData("'Expired', 0, 'Available', NULL, 'LedgerEntry', NULL")]
    [InlineData("'Adjustment', 0, 'Available', NULL, 'Admin', 'x'")]
    [InlineData("'Adjustment', 5, 'Available', 5, 'Admin', NULL")]
    [InlineData("'Adjustment', 5, 'Available', 5, 'Admin', repeat('x', 201)")]
    [InlineData("'Gift', 5, 'Available', 5, 'Admin', NULL")]
    [InlineData("'Spent', -5, 'Pending', NULL, 'Order', NULL")]
    [InlineData("'Adjustment', 5, 'Pending', NULL, 'Admin', 'x'")]
    [InlineData("'Earned', 5, 'Granted', 5, 'CampaignReward', NULL")]
    [InlineData("'Earned', 5, 'Available', 6, 'CampaignReward', NULL")]
    [InlineData("'Earned', 5, 'Available', -1, 'CampaignReward', NULL")]
    [InlineData("'Spent', -5, 'Available', 0, 'Order', NULL")]
    [InlineData("'Earned', 5, 'Available', 5, 'Friend', NULL")]
    public async Task LedgerChecks_RejectInvalidRows(string values)
    {
        var ex = await Should.ThrowAsync<PostgresException>(() => InsertLedgerAsync(values, Guid.CreateVersion7()));

        ex.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    /// <summary>A3a: a reversal that found nothing to take is recorded, and once only.</summary>
    [Fact]
    public async Task ReversalOfZero_IsAccepted_OncePerReward()
    {
        const string Zero = "'Reversed', 0, 'Available', NULL, 'CampaignReward', NULL";
        var reward = Guid.CreateVersion7();
        await InsertLedgerAsync(Zero, reward);

        (await Should.ThrowAsync<PostgresException>(() => InsertLedgerAsync(Zero, reward))).ConstraintName.ShouldBe("ux_reward_ledger_source");
    }

    [Fact]
    public async Task SourceIndex_IsUniquePerEntryType_ExceptForExpired()
    {
        var source = Guid.CreateVersion7();
        await InsertLedgerAsync("'Earned', 5, 'Available', 5, 'CampaignReward', NULL", source);
        await InsertLedgerAsync("'Reversed', -5, 'Available', NULL, 'CampaignReward', NULL", source);
        await InsertLedgerAsync("'Expired', -5, 'Available', NULL, 'LedgerEntry', NULL", source);
        await InsertLedgerAsync("'Expired', -5, 'Available', NULL, 'LedgerEntry', NULL", source);

        var ex = await Should.ThrowAsync<PostgresException>(() => InsertLedgerAsync("'Earned', 7, 'Pending', NULL, 'CampaignReward', NULL", source));

        ex.ConstraintName.ShouldBe("ux_reward_ledger_source");
    }

    /// <summary>A4a: one key gives one adjustment, whatever the sign and the customer.</summary>
    [Fact]
    public async Task SourceIndex_AllowsOneAdjustmentPerKey()
    {
        var key = Guid.CreateVersion7();
        await InsertLedgerAsync(Addition, key);
        await InsertLedgerAsync(Addition, Guid.CreateVersion7());

        foreach (var second in new[] { Addition, Deduction })
        {
            (await Should.ThrowAsync<PostgresException>(() => InsertLedgerAsync(second, key))).ConstraintName.ShouldBe("ux_reward_ledger_source");
        }
    }

    /// <summary>A4a: an adjustment has an admin, and exactly the additions are lots with an expiry.</summary>
    [Theory]
    [InlineData(Addition, true, true, true)]
    [InlineData(Deduction, true, false, true)]
    [InlineData(Addition, false, true, false)]
    [InlineData(Deduction, false, false, false)]
    [InlineData(Addition, true, false, false)]
    [InlineData(Deduction, true, true, false)]
    [InlineData("'Adjustment', 5, 'Available', NULL, 'Admin', 'x'", true, true, false)]
    [InlineData("'Adjustment', 5, 'Available', 5, 'Order', 'x'", true, true, false)]
    public async Task AdjustmentCheck_NeedsAnAdmin_AndAnExpiryForAdditionsOnly(string values, bool hasAdmin, bool hasExpiry, bool valid)
    {
        var insert = InsertLedgerAsync(values, Guid.CreateVersion7(), hasAdmin: hasAdmin, hasExpiry: hasExpiry);

        if (valid)
        {
            await insert;
        }
        else
        {
            (await Should.ThrowAsync<PostgresException>(() => insert)).ConstraintName.ShouldBe("ck_reward_ledger_adjustment");
        }
    }

    /// <summary>A3a: only restored credit has an origin, and it always has one and is always a lot.</summary>
    [Theory]
    [InlineData("'SpendReversed', 5, 'Available', 5, 'Order', NULL", false, "ck_reward_ledger_origin")]
    [InlineData("'Earned', 5, 'Available', 5, 'CampaignReward', NULL", true, "ck_reward_ledger_origin")]
    [InlineData("'Spent', -5, 'Available', NULL, 'Order', NULL", true, "ck_reward_ledger_origin")]
    [InlineData("'SpendReversed', 5, 'Available', NULL, 'Order', NULL", true, "ck_reward_ledger_restored_lot")]
    public async Task RestoreChecks_RejectInvalidRows(string values, bool hasOrigin, string constraint)
    {
        var origin = await InsertOriginAsync();

        var ex = await Should.ThrowAsync<PostgresException>(() => InsertLedgerAsync(values, Guid.CreateVersion7(), hasOrigin ? origin : null));

        ex.ConstraintName.ShouldBe(constraint);
    }

    [Fact]
    public async Task RestoredIndex_AllowsOneRowPerOrderAndOrigin_AndTheOriginMustExist()
    {
        const string Restored = "'SpendReversed', 5, 'Available', 5, 'Order', NULL";
        var order = Guid.CreateVersion7();
        var origin = await InsertOriginAsync();
        await InsertLedgerAsync(Restored, order, origin);
        await InsertLedgerAsync(Restored, order, await InsertOriginAsync());
        await InsertLedgerAsync(Restored, Guid.CreateVersion7(), origin);

        (await Should.ThrowAsync<PostgresException>(() => InsertLedgerAsync(Restored, order, origin))).ConstraintName.ShouldBe("ux_reward_ledger_restored");
        (await Should.ThrowAsync<PostgresException>(() => InsertLedgerAsync(Restored, order, Guid.CreateVersion7())))
            .ConstraintName.ShouldBe("fk_reward_ledger_reward_ledger_origin_entry_id");
    }

    [Theory]
    [InlineData("INSERT INTO rewards.reward_balances VALUES (gen_random_uuid(), 0, -1, now())", "ck_reward_balances_pending")]
    [InlineData("INSERT INTO rewards.reward_spend_allocations VALUES (gen_random_uuid(), gen_random_uuid(), 0)", "ck_reward_spend_allocations_amount")]
    public async Task OtherChecks_RejectInvalidRows(string sql, string constraint) =>
        (await Should.ThrowAsync<PostgresException>(() => factory.ExecuteAsync(sql))).ConstraintName.ShouldBe(constraint);

    private async Task<Guid> InsertOriginAsync()
    {
        var id = Guid.CreateVersion7();
        await InsertLedgerAsync("'Earned', 5, 'Available', 0, 'CampaignReward', NULL", Guid.CreateVersion7(), id: id);
        return id;
    }

    /// <summary>Adjustments get an admin, and additions an expiry, unless the test says otherwise. The expiry is far away, so no job test meets these rows.</summary>
    private Task InsertLedgerAsync(string values, Guid source, Guid? origin = null, Guid? id = null, bool? hasAdmin = null, bool? hasExpiry = null)
    {
        var parts = values.Split(", ", 6);
        var isAdjustment = parts[0] == "'Adjustment'";
        var adminSql = hasAdmin ?? isAdjustment ? "gen_random_uuid()" : "NULL";
        var expirySql = hasExpiry ?? (isAdjustment && !parts[1].StartsWith('-')) ? "now() + interval '100 years'" : "NULL";
        var originSql = origin is null ? "NULL" : $"'{origin}'";
        return factory.ExecuteAsync(
            $"""
            INSERT INTO rewards.reward_ledger
                (id, customer_id, entry_type, amount, state, remaining_amount, source_type, source_id, reason, created_at, origin_entry_id, created_by_admin_id, expires_at)
            VALUES ('{id ?? Guid.CreateVersion7()}', gen_random_uuid(), {parts[0]}, {parts[1]}, {parts[2]}, {parts[3]}, {parts[4]}, '{source}', {parts[5]}, now(), {originSql}, {adminSql}, {expirySql})
            """);
    }
}
