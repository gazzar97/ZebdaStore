using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zebda.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCampaigns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "gamification");

            migrationBuilder.CreateTable(
                name: "campaigns",
                schema: "gamification",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    banner_image_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    rules = table.Column<string>(type: "jsonb", nullable: false),
                    rules_version = table.Column<int>(type: "integer", nullable: false),
                    budget_limit = table.Column<long>(type: "bigint", nullable: true),
                    reward_cost_committed = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    paused_by_budget = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_campaigns", x => x.id);
                    table.CheckConstraint("ck_campaigns_budget_limit", "budget_limit > 0");
                    table.CheckConstraint("ck_campaigns_paused_by_budget", "NOT paused_by_budget OR status = 'Paused'");
                    table.CheckConstraint("ck_campaigns_priority", "priority BETWEEN 0 AND 1000");
                    table.CheckConstraint("ck_campaigns_reward_cost_committed", "reward_cost_committed >= 0");
                    table.CheckConstraint("ck_campaigns_status", "status IN ('Draft', 'Scheduled', 'Active', 'Paused', 'Ended')");
                    table.CheckConstraint("ck_campaigns_type", "type IN ('GroupOrder')");
                    table.CheckConstraint("ck_campaigns_window", "starts_at < ends_at");
                });

            migrationBuilder.CreateIndex(
                name: "ix_campaigns_status",
                schema: "gamification",
                table: "campaigns",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "campaigns",
                schema: "gamification");
        }
    }
}
