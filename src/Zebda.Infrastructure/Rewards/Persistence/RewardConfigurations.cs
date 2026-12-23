using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Domain.Rewards;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Rewards.Persistence;

internal static class RewardChecks
{
    public static string In<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(v => $"'{v}'"))})";
}

/// <summary>05 §3.7 <c>rewards.reward_ledger</c>: append-only; not auditable (the ledger is its own trail).</summary>
internal sealed class RewardLedgerEntryConfiguration : IEntityTypeConfiguration<RewardLedgerEntry>
{
    public void Configure(EntityTypeBuilder<RewardLedgerEntry> builder)
    {
        builder.ToTable("reward_ledger", Schemas.Rewards, table =>
        {
            table.HasCheckConstraint("ck_reward_ledger_entry_type", RewardChecks.In<RewardEntryType>("entry_type"));
            table.HasCheckConstraint(
                "ck_reward_ledger_amount",
                "(entry_type IN ('Earned', 'SpendReversed') AND amount > 0) OR (entry_type IN ('Spent', 'Expired') AND amount < 0) "
                + "OR (entry_type = 'Reversed' AND amount <= 0) OR (entry_type = 'Adjustment' AND amount <> 0)");
            table.HasCheckConstraint("ck_reward_ledger_state", RewardChecks.In<RewardEntryState>("state"));
            table.HasCheckConstraint("ck_reward_ledger_pending", "state <> 'Pending' OR entry_type IN ('Earned', 'Reversed')");
            table.HasCheckConstraint("ck_reward_ledger_remaining_amount", "remaining_amount IS NULL OR (remaining_amount >= 0 AND remaining_amount <= amount)");
            table.HasCheckConstraint("ck_reward_ledger_source_type", RewardChecks.In<RewardSourceType>("source_type"));
            table.HasCheckConstraint(
                "ck_reward_ledger_reason",
                "(entry_type <> 'Adjustment' OR reason IS NOT NULL) AND (reason IS NULL OR char_length(reason) <= 200)");
            table.HasCheckConstraint("ck_reward_ledger_origin", "(entry_type = 'SpendReversed') = (origin_entry_id IS NOT NULL)");
            table.HasCheckConstraint("ck_reward_ledger_restored_lot", "entry_type <> 'SpendReversed' OR remaining_amount IS NOT NULL");
            table.HasCheckConstraint(
                "ck_reward_ledger_adjustment",
                "entry_type <> 'Adjustment' OR (source_type = 'Admin' AND created_by_admin_id IS NOT NULL "
                + "AND (remaining_amount IS NOT NULL) = (amount > 0) AND (expires_at IS NOT NULL) = (amount > 0))");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.EntryType).HasConversion<string>().IsRequired();
        builder.Property(e => e.State).HasConversion<string>().IsRequired();
        builder.Property(e => e.SourceType).HasConversion<string>().IsRequired();

        builder.HasOne<RewardLedgerEntry>().WithMany().HasForeignKey(e => e.OriginEntryId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.CustomerId, e.CreatedAt, e.Id }).IsDescending(false, true, true);
        builder.HasIndex(e => new { e.SourceType, e.SourceId, e.EntryType })
            .IsUnique()
            .HasFilter("entry_type IN ('Earned', 'Spent', 'Reversed', 'Adjustment')")
            .HasDatabaseName(RewardConstraints.LedgerSource);
        builder.HasIndex(e => new { e.SourceId, e.OriginEntryId })
            .IsUnique()
            .HasFilter("entry_type = 'SpendReversed'")
            .HasDatabaseName("ux_reward_ledger_restored");
        builder.HasIndex(e => e.OriginEntryId).HasFilter("origin_entry_id IS NOT NULL").HasDatabaseName("ix_reward_ledger_origin");
        builder.HasIndex(e => new { e.CustomerId, e.ExpiresAt }).HasFilter("remaining_amount > 0").HasDatabaseName("ix_reward_ledger_open_lots");
        builder.HasIndex(e => e.ExpiresAt).HasFilter("remaining_amount > 0").HasDatabaseName("ix_reward_ledger_open_lots_expiry");
    }
}

/// <summary>05 §3.7 <c>rewards.reward_spend_allocations</c>.</summary>
internal sealed class RewardSpendAllocationConfiguration : IEntityTypeConfiguration<RewardSpendAllocation>
{
    public void Configure(EntityTypeBuilder<RewardSpendAllocation> builder)
    {
        builder.ToTable("reward_spend_allocations", Schemas.Rewards, table =>
            table.HasCheckConstraint("ck_reward_spend_allocations_amount", "amount > 0"));
        builder.HasKey(a => new { a.SpendEntryId, a.LotEntryId });
        builder.HasOne<RewardLedgerEntry>().WithMany().HasForeignKey(a => a.SpendEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RewardLedgerEntry>().WithMany().HasForeignKey(a => a.LotEntryId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>05 §3.7 <c>rewards.reward_balances</c>: its row lock serialises every write, so it has no <c>xmin</c> token.</summary>
internal sealed class RewardAccountConfiguration : IEntityTypeConfiguration<RewardAccount>
{
    public void Configure(EntityTypeBuilder<RewardAccount> builder)
    {
        builder.ToTable("reward_balances", Schemas.Rewards, table =>
            table.HasCheckConstraint("ck_reward_balances_pending", "pending >= 0"));
        builder.HasKey(a => a.CustomerId);
        builder.Property(a => a.CustomerId).ValueGeneratedNever();
        builder.Ignore(a => a.NewEntries);
        builder.Ignore(a => a.NewAllocations);
    }
}
