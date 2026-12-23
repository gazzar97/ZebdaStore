using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zebda.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRewardAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_reward_ledger_source",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropCheckConstraint(
                name: "ck_app_settings_key",
                schema: "platform",
                table: "app_settings");

            migrationBuilder.CreateIndex(
                name: "ux_reward_ledger_source",
                schema: "rewards",
                table: "reward_ledger",
                columns: new[] { "source_type", "source_id", "entry_type" },
                unique: true,
                filter: "entry_type IN ('Earned', 'Spent', 'Reversed', 'Adjustment')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reward_ledger_adjustment",
                schema: "rewards",
                table: "reward_ledger",
                sql: "entry_type <> 'Adjustment' OR (source_type = 'Admin' AND created_by_admin_id IS NOT NULL AND (remaining_amount IS NOT NULL) = (amount > 0) AND (expires_at IS NOT NULL) = (amount > 0))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_app_settings_key",
                schema: "platform",
                table: "app_settings",
                sql: "key IN ('delivery', 'discountCap', 'otp', 'rewards')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_reward_ledger_source",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reward_ledger_adjustment",
                schema: "rewards",
                table: "reward_ledger");

            migrationBuilder.DropCheckConstraint(
                name: "ck_app_settings_key",
                schema: "platform",
                table: "app_settings");

            migrationBuilder.CreateIndex(
                name: "ux_reward_ledger_source",
                schema: "rewards",
                table: "reward_ledger",
                columns: new[] { "source_type", "source_id", "entry_type" },
                unique: true,
                filter: "entry_type IN ('Earned', 'Spent', 'Reversed')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_app_settings_key",
                schema: "platform",
                table: "app_settings",
                sql: "key IN ('delivery', 'discountCap', 'otp')");
        }
    }
}
