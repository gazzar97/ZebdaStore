using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zebda.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRewards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "rewards");

            migrationBuilder.CreateTable(
                name: "reward_balances",
                schema: "rewards",
                columns: table => new
                {
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    available = table.Column<long>(type: "bigint", nullable: false),
                    pending = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reward_balances", x => x.customer_id);
                    table.CheckConstraint("ck_reward_balances_pending", "pending >= 0");
                });

            migrationBuilder.CreateTable(
                name: "reward_ledger",
                schema: "rewards",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entry_type = table.Column<string>(type: "text", nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    available_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    remaining_amount = table.Column<long>(type: "bigint", nullable: true),
                    source_type = table.Column<string>(type: "text", nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    created_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reward_ledger", x => x.id);
                    table.CheckConstraint("ck_reward_ledger_amount", "(entry_type IN ('Earned', 'SpendReversed') AND amount > 0) OR (entry_type IN ('Spent', 'Reversed', 'Expired') AND amount < 0) OR (entry_type = 'Adjustment' AND amount <> 0)");
                    table.CheckConstraint("ck_reward_ledger_entry_type", "entry_type IN ('Earned', 'Spent', 'SpendReversed', 'Reversed', 'Expired', 'Adjustment')");
                    table.CheckConstraint("ck_reward_ledger_pending", "state <> 'Pending' OR entry_type IN ('Earned', 'Reversed')");
                    table.CheckConstraint("ck_reward_ledger_reason", "(entry_type <> 'Adjustment' OR reason IS NOT NULL) AND (reason IS NULL OR char_length(reason) <= 200)");
                    table.CheckConstraint("ck_reward_ledger_remaining_amount", "remaining_amount IS NULL OR (remaining_amount >= 0 AND remaining_amount <= amount)");
                    table.CheckConstraint("ck_reward_ledger_source_type", "source_type IN ('CampaignReward', 'Order', 'Admin', 'LedgerEntry')");
                    table.CheckConstraint("ck_reward_ledger_state", "state IN ('Pending', 'Available')");
                });

            migrationBuilder.CreateTable(
                name: "reward_spend_allocations",
                schema: "rewards",
                columns: table => new
                {
                    spend_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reward_spend_allocations", x => new { x.spend_entry_id, x.lot_entry_id });
                    table.CheckConstraint("ck_reward_spend_allocations_amount", "amount > 0");
                    table.ForeignKey(
                        name: "fk_reward_spend_allocations_reward_ledger_lot_entry_id",
                        column: x => x.lot_entry_id,
                        principalSchema: "rewards",
                        principalTable: "reward_ledger",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reward_spend_allocations_reward_ledger_spend_entry_id",
                        column: x => x.spend_entry_id,
                        principalSchema: "rewards",
                        principalTable: "reward_ledger",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reward_ledger_customer_id_created_at_id",
                schema: "rewards",
                table: "reward_ledger",
                columns: new[] { "customer_id", "created_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_reward_ledger_open_lots",
                schema: "rewards",
                table: "reward_ledger",
                columns: new[] { "customer_id", "expires_at" },
                filter: "remaining_amount > 0");

            migrationBuilder.CreateIndex(
                name: "ix_reward_ledger_open_lots_expiry",
                schema: "rewards",
                table: "reward_ledger",
                column: "expires_at",
                filter: "remaining_amount > 0");

            migrationBuilder.CreateIndex(
                name: "ux_reward_ledger_source",
                schema: "rewards",
                table: "reward_ledger",
                columns: new[] { "source_type", "source_id", "entry_type" },
                unique: true,
                filter: "entry_type IN ('Earned', 'Spent', 'SpendReversed', 'Reversed')");

            migrationBuilder.CreateIndex(
                name: "ix_reward_spend_allocations_lot_entry_id",
                schema: "rewards",
                table: "reward_spend_allocations",
                column: "lot_entry_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reward_balances",
                schema: "rewards");

            migrationBuilder.DropTable(
                name: "reward_spend_allocations",
                schema: "rewards");

            migrationBuilder.DropTable(
                name: "reward_ledger",
                schema: "rewards");
        }
    }
}
