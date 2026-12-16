using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zebda.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerPasswordAndVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "failed_login_count",
                schema: "identity",
                table: "customers",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_verified",
                schema: "identity",
                table: "customers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "lockout_until",
                schema: "identity",
                table: "customers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "password_hash",
                schema: "identity",
                table: "customers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "password_set_at",
                schema: "identity",
                table: "customers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "verified_at",
                schema: "identity",
                table: "customers",
                type: "timestamp with time zone",
                nullable: true);

            // Backfill (D-055, docs/05 §3.1): every existing customer signed up through OTP verify. Must run before
            // ck_customers_verified is added.
            migrationBuilder.Sql("UPDATE identity.customers SET is_verified = true, verified_at = created_at;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_customers_password_set",
                schema: "identity",
                table: "customers",
                sql: "(password_hash IS NULL) = (password_set_at IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_customers_verified",
                schema: "identity",
                table: "customers",
                sql: "is_verified = (verified_at IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_customers_password_set",
                schema: "identity",
                table: "customers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_customers_verified",
                schema: "identity",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "failed_login_count",
                schema: "identity",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "is_verified",
                schema: "identity",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "lockout_until",
                schema: "identity",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "password_hash",
                schema: "identity",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "password_set_at",
                schema: "identity",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "verified_at",
                schema: "identity",
                table: "customers");
        }
    }
}
