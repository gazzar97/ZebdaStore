using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zebda.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCartAndPricing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "cart");

            migrationBuilder.EnsureSchema(
                name: "pricing");

            migrationBuilder.CreateTable(
                name: "app_settings",
                schema: "platform",
                columns: table => new
                {
                    key = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<string>(type: "jsonb", nullable: false),
                    updated_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_settings", x => x.key);
                    table.CheckConstraint("ck_app_settings_key", "key IN ('delivery', 'discountCap', 'otp')");
                });

            migrationBuilder.CreateTable(
                name: "carts",
                schema: "cart",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_carts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "promo_codes",
                schema: "pricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    discount_type = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<long>(type: "bigint", nullable: false),
                    min_subtotal = table.Column<long>(type: "bigint", nullable: true),
                    max_discount = table.Column<long>(type: "bigint", nullable: true),
                    usage_limit_total = table.Column<int>(type: "integer", nullable: true),
                    usage_limit_per_customer = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    times_redeemed = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    new_customers_only = table.Column<bool>(type: "boolean", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_stackable = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_promo_codes", x => x.id);
                    table.CheckConstraint("ck_promo_codes_code", "code ~ '^[A-Z0-9]{3,20}$'");
                    table.CheckConstraint("ck_promo_codes_discount_type", "discount_type IN ('Percent', 'Fixed')");
                    table.CheckConstraint("ck_promo_codes_max_discount", "max_discount IS NULL OR (max_discount > 0 AND discount_type = 'Percent')");
                    table.CheckConstraint("ck_promo_codes_min_subtotal", "min_subtotal IS NULL OR min_subtotal > 0");
                    table.CheckConstraint("ck_promo_codes_status", "status IN ('Draft', 'Active', 'Paused', 'Ended')");
                    table.CheckConstraint("ck_promo_codes_times_redeemed", "times_redeemed >= 0");
                    table.CheckConstraint("ck_promo_codes_usage_limit_per_customer", "usage_limit_per_customer BETWEEN 1 AND 100");
                    table.CheckConstraint("ck_promo_codes_usage_limit_total", "usage_limit_total IS NULL OR usage_limit_total BETWEEN 1 AND 1000000");
                    table.CheckConstraint("ck_promo_codes_value", "value > 0");
                    table.CheckConstraint("ck_promo_codes_window", "ends_at IS NULL OR starts_at < ends_at");
                });

            migrationBuilder.CreateTable(
                name: "promotions",
                schema: "pricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    scope = table.Column<string>(type: "text", nullable: false),
                    target_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    discount_type = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<long>(type: "bigint", nullable: false),
                    min_subtotal = table.Column<long>(type: "bigint", nullable: true),
                    max_discount = table.Column<long>(type: "bigint", nullable: true),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    is_stackable = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_promotions", x => x.id);
                    table.CheckConstraint("ck_promotions_discount_type", "discount_type IN ('Percent', 'Fixed')");
                    table.CheckConstraint("ck_promotions_max_discount", "max_discount IS NULL OR (max_discount > 0 AND discount_type = 'Percent')");
                    table.CheckConstraint("ck_promotions_min_subtotal", "min_subtotal IS NULL OR min_subtotal > 0");
                    table.CheckConstraint("ck_promotions_priority", "priority BETWEEN 0 AND 1000");
                    table.CheckConstraint("ck_promotions_scope", "scope IN ('Cart', 'Category', 'Product')");
                    table.CheckConstraint("ck_promotions_status", "status IN ('Draft', 'Active', 'Paused', 'Ended')");
                    table.CheckConstraint("ck_promotions_targets", "(scope = 'Cart') = (cardinality(target_ids) = 0)");
                    table.CheckConstraint("ck_promotions_value", "value > 0");
                    table.CheckConstraint("ck_promotions_window", "ends_at IS NULL OR starts_at < ends_at");
                });

            migrationBuilder.CreateTable(
                name: "cart_items",
                schema: "cart",
                columns: table => new
                {
                    cart_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cart_items", x => new { x.cart_id, x.variant_id });
                    table.CheckConstraint("ck_cart_items_quantity", "quantity BETWEEN 1 AND 999");
                    table.ForeignKey(
                        name: "fk_cart_items_carts_cart_id",
                        column: x => x.cart_id,
                        principalSchema: "cart",
                        principalTable: "carts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "promo_code_redemptions",
                schema: "pricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    promo_code_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_promo_code_redemptions", x => x.id);
                    table.CheckConstraint("ck_promo_code_redemptions_amount", "amount > 0");
                    table.CheckConstraint("ck_promo_code_redemptions_status", "status IN ('Applied', 'Reversed')");
                    table.ForeignKey(
                        name: "fk_promo_code_redemptions_promo_codes_promo_code_id",
                        column: x => x.promo_code_id,
                        principalSchema: "pricing",
                        principalTable: "promo_codes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_carts_customer_id",
                schema: "cart",
                table: "carts",
                column: "customer_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_promo_code_redemptions_applied",
                schema: "pricing",
                table: "promo_code_redemptions",
                columns: new[] { "promo_code_id", "customer_id" },
                filter: "status = 'Applied'");

            migrationBuilder.CreateIndex(
                name: "ix_promo_code_redemptions_promo_code_id_order_id",
                schema: "pricing",
                table: "promo_code_redemptions",
                columns: new[] { "promo_code_id", "order_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_promo_codes_status",
                schema: "pricing",
                table: "promo_codes",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ux_promo_codes_code",
                schema: "pricing",
                table: "promo_codes",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_promotions_status",
                schema: "pricing",
                table: "promotions",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "app_settings",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "cart_items",
                schema: "cart");

            migrationBuilder.DropTable(
                name: "promo_code_redemptions",
                schema: "pricing");

            migrationBuilder.DropTable(
                name: "promotions",
                schema: "pricing");

            migrationBuilder.DropTable(
                name: "carts",
                schema: "cart");

            migrationBuilder.DropTable(
                name: "promo_codes",
                schema: "pricing");
        }
    }
}
