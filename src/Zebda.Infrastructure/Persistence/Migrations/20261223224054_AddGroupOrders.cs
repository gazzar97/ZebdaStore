using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zebda.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "gamification_events",
                schema: "gamification",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    campaign_id = table.Column<Guid>(type: "uuid", nullable: true),
                    group_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    type = table.Column<string>(type: "text", nullable: false),
                    data = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gamification_events", x => x.id);
                    table.CheckConstraint("ck_gamification_events_type", "type IN ('GroupCreated', 'MemberJoined', 'MemberLeft', 'MemberRemoved', 'ItemsChanged', 'CheckedOut', 'ExpiringSoon', 'TierReached', 'Expired', 'Cancelled', 'RewardApplied', 'RewardGranted', 'RewardReversed', 'FraudSignal')");
                });

            migrationBuilder.CreateTable(
                name: "group_orders",
                schema: "gamification",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    campaign_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rules_snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    organiser_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invite_code = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    template_items = table.Column<string>(type: "jsonb", nullable: true),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    qualifying_members_at_checkout = table.Column<int>(type: "integer", nullable: true),
                    flagged_suspicious = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    flag_reason = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    items_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    items_notified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expiring_notified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    close_reason = table.Column<string>(type: "text", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_group_orders", x => x.id);
                    table.CheckConstraint("ck_group_orders_closed_at", "(status = 'Open') = (closed_at IS NULL)");
                    table.CheckConstraint("ck_group_orders_expires_at", "expires_at > created_at");
                    table.CheckConstraint("ck_group_orders_order_id", "(status = 'CheckedOut') = (order_id IS NOT NULL)");
                    table.CheckConstraint("ck_group_orders_status", "status IN ('Open', 'CheckedOut', 'Expired', 'Cancelled')");
                    table.ForeignKey(
                        name: "fk_group_orders_campaigns_campaign_id",
                        column: x => x.campaign_id,
                        principalSchema: "gamification",
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "campaign_rewards",
                schema: "gamification",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    campaign_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beneficiary_customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beneficiary_role = table.Column<string>(type: "text", nullable: false),
                    reward_kind = table.Column<string>(type: "text", nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    tier_reached = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_campaign_rewards", x => x.id);
                    table.CheckConstraint("ck_campaign_rewards_amount", "amount > 0");
                    table.CheckConstraint("ck_campaign_rewards_beneficiary_role", "beneficiary_role IN ('Organiser', 'Invitee')");
                    table.CheckConstraint("ck_campaign_rewards_reward_kind", "reward_kind IN ('InstantPercent', 'InstantFixed', 'Credit')");
                    table.CheckConstraint("ck_campaign_rewards_status", "status IN ('Applied', 'Pending', 'Granted', 'Reversed', 'Void')");
                    table.CheckConstraint("ck_campaign_rewards_tier_reached", "tier_reached >= 0");
                    table.ForeignKey(
                        name: "fk_campaign_rewards_campaigns_campaign_id",
                        column: x => x.campaign_id,
                        principalSchema: "gamification",
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_campaign_rewards_group_orders_group_order_id",
                        column: x => x.group_order_id,
                        principalSchema: "gamification",
                        principalTable: "group_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "group_order_members",
                schema: "gamification",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false),
                    joined_via = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    is_new_customer_at_join = table.Column<bool>(type: "boolean", nullable: false),
                    qualification_status = table.Column<string>(type: "text", nullable: true),
                    disqualification_reason = table.Column<string>(type: "text", nullable: true),
                    join_device_hash = table.Column<string>(type: "text", nullable: true),
                    join_ip = table.Column<string>(type: "text", nullable: true),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    left_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_group_order_members", x => x.id);
                    table.CheckConstraint("ck_group_order_members_disqualification_reason", "disqualification_reason IN ('AccountInactive', 'HasDeliveredOrder', 'CountedBefore', 'PairLimitReached', 'DeviceSharedWithOrganiser', 'TooManyAccountsOnDevice', 'TemplateUnavailable', 'ParticipationNotMet', 'DeviceSharedWithMember')");
                    table.CheckConstraint("ck_group_order_members_joined_via", "joined_via IN ('App', 'Web')");
                    table.CheckConstraint("ck_group_order_members_left_at", "(status = 'Active') = (left_at IS NULL)");
                    table.CheckConstraint("ck_group_order_members_qualification_status", "qualification_status IN ('Qualified', 'NotQualified')");
                    table.CheckConstraint("ck_group_order_members_reason_set", "(qualification_status IS NOT DISTINCT FROM 'NotQualified') = (disqualification_reason IS NOT NULL)");
                    table.CheckConstraint("ck_group_order_members_role", "role IN ('Organiser', 'Member')");
                    table.CheckConstraint("ck_group_order_members_status", "status IN ('Active', 'Left', 'Removed')");
                    table.ForeignKey(
                        name: "fk_group_order_members_group_orders_group_order_id",
                        column: x => x.group_order_id,
                        principalSchema: "gamification",
                        principalTable: "group_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "group_order_items",
                schema: "gamification",
                columns: table => new
                {
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_group_order_items", x => new { x.member_id, x.variant_id });
                    table.CheckConstraint("ck_group_order_items_quantity", "quantity BETWEEN 1 AND 999");
                    table.ForeignKey(
                        name: "fk_group_order_items_group_order_members_member_id",
                        column: x => x.member_id,
                        principalSchema: "gamification",
                        principalTable: "group_order_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_group_order_items_group_orders_group_order_id",
                        column: x => x.group_order_id,
                        principalSchema: "gamification",
                        principalTable: "group_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_campaign_rewards_campaign_id_status",
                schema: "gamification",
                table: "campaign_rewards",
                columns: new[] { "campaign_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_campaign_rewards_order_id",
                schema: "gamification",
                table: "campaign_rewards",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ux_campaign_rewards_group_beneficiary",
                schema: "gamification",
                table: "campaign_rewards",
                columns: new[] { "group_order_id", "beneficiary_customer_id", "beneficiary_role" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_gamification_events_campaign_id_created_at",
                schema: "gamification",
                table: "gamification_events",
                columns: new[] { "campaign_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_group_order_items_group_order_id",
                schema: "gamification",
                table: "group_order_items",
                column: "group_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_group_order_members_customer_id_status",
                schema: "gamification",
                table: "group_order_members",
                columns: new[] { "customer_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_group_order_members_join_ip_joined_at",
                schema: "gamification",
                table: "group_order_members",
                columns: new[] { "join_ip", "joined_at" });

            migrationBuilder.CreateIndex(
                name: "ux_group_order_members_group_customer",
                schema: "gamification",
                table: "group_order_members",
                columns: new[] { "group_order_id", "customer_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_group_orders_campaign_id",
                schema: "gamification",
                table: "group_orders",
                column: "campaign_id");

            migrationBuilder.CreateIndex(
                name: "ix_group_orders_organiser_id_created_at",
                schema: "gamification",
                table: "group_orders",
                columns: new[] { "organiser_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_group_orders_status_expires_at",
                schema: "gamification",
                table: "group_orders",
                columns: new[] { "status", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "ux_group_orders_invite_code",
                schema: "gamification",
                table: "group_orders",
                column: "invite_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_group_orders_open_organiser_campaign",
                schema: "gamification",
                table: "group_orders",
                columns: new[] { "organiser_id", "campaign_id" },
                unique: true,
                filter: "status = 'Open'");

            migrationBuilder.CreateIndex(
                name: "ux_group_orders_order_id",
                schema: "gamification",
                table: "group_orders",
                column: "order_id",
                unique: true,
                filter: "order_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "campaign_rewards",
                schema: "gamification");

            migrationBuilder.DropTable(
                name: "gamification_events",
                schema: "gamification");

            migrationBuilder.DropTable(
                name: "group_order_items",
                schema: "gamification");

            migrationBuilder.DropTable(
                name: "group_order_members",
                schema: "gamification");

            migrationBuilder.DropTable(
                name: "group_orders",
                schema: "gamification");
        }
    }
}
