using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zebda.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRewardRestore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_reward_ledger_source",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reward_ledger_amount",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.AddColumn<Guid>(
                name: "origin_entry_id",
                schema: "rewards",
                table: "reward_ledger",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_reward_ledger_origin",
                schema: "rewards",
                table: "reward_ledger",
                column: "origin_entry_id",
                filter: "origin_entry_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_reward_ledger_restored",
                schema: "rewards",
                table: "reward_ledger",
                columns: new[] { "source_id", "origin_entry_id" },
                unique: true,
                filter: "entry_type = 'SpendReversed'");

            migrationBuilder.CreateIndex(
                name: "ux_reward_ledger_source",
                schema: "rewards",
                table: "reward_ledger",
                columns: new[] { "source_type", "source_id", "entry_type" },
                unique: true,
                filter: "entry_type IN ('Earned', 'Spent', 'Reversed')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reward_ledger_amount",
                schema: "rewards",
                table: "reward_ledger",
                sql: "(entry_type IN ('Earned', 'SpendReversed') AND amount > 0) OR (entry_type IN ('Spent', 'Expired') AND amount < 0) OR (entry_type = 'Reversed' AND amount <= 0) OR (entry_type = 'Adjustment' AND amount <> 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reward_ledger_origin",
                schema: "rewards",
                table: "reward_ledger",
                sql: "(entry_type = 'SpendReversed') = (origin_entry_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reward_ledger_restored_lot",
                schema: "rewards",
                table: "reward_ledger",
                sql: "entry_type <> 'SpendReversed' OR remaining_amount IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_reward_ledger_reward_ledger_origin_entry_id",
                schema: "rewards",
                table: "reward_ledger",
                column: "origin_entry_id",
                principalSchema: "rewards",
                principalTable: "reward_ledger",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_reward_ledger_reward_ledger_origin_entry_id",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropIndex(
                name: "ix_reward_ledger_origin",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropIndex(
                name: "ux_reward_ledger_restored",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropIndex(
                name: "ux_reward_ledger_source",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reward_ledger_amount",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reward_ledger_origin",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reward_ledger_restored_lot",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropColumn(
                name: "origin_entry_id",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.CreateIndex(
                name: "ux_reward_ledger_source",
                schema: "rewards",
                table: "reward_ledger",
                columns: new[] { "source_type", "source_id", "entry_type" },
                unique: true,
                filter: "entry_type IN ('Earned', 'Spent', 'SpendReversed', 'Reversed')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reward_ledger_amount",
                schema: "rewards",
                table: "reward_ledger",
                sql: "(entry_type IN ('Earned', 'SpendReversed') AND amount > 0) OR (entry_type IN ('Spent', 'Reversed', 'Expired') AND amount < 0) OR (entry_type = 'Adjustment' AND amount <> 0)");
        }
    }
}
