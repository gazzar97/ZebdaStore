using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 2: the AddIdentity migration creates the identity tables of docs/05 §3.1.</summary>
[Collection(ApiCollection.Name)]
public class IdentitySchemaTests(ZebdaApiFactory factory)
{
    private const string Tz = "timestamp with time zone";

    public static TheoryData<string, string[]> ExpectedColumns => new()
    {
        {
            "customers",
            [
                "id uuid NO", "phone_e164 text NO", "full_name text YES", "email text YES", "status text NO",
                $"first_delivered_order_at {Tz} YES", "signup_channel text NO", "blocked_reason text YES",
                $"deletion_requested_at {Tz} YES", $"created_at {Tz} NO", $"updated_at {Tz} NO",
                "is_verified boolean NO", $"verified_at {Tz} YES", "password_hash text YES", $"password_set_at {Tz} YES",
                "failed_login_count integer NO", $"lockout_until {Tz} YES",
            ]
        },
        {
            "customer_addresses",
            [
                "id uuid NO", "customer_id uuid NO", "label text NO", "governorate text NO", "city_area text NO", "street text NO",
                "building text YES", "floor text YES", "apartment text YES", "landmark text YES",
                "latitude numeric YES", "longitude numeric YES", "is_default boolean NO", $"created_at {Tz} NO", $"updated_at {Tz} NO",
            ]
        },
        {
            "otp_challenges",
            [
                "id uuid NO", "phone_e164 text NO", "code_hash bytea NO", $"expires_at {Tz} NO", "attempts integer NO",
                $"consumed_at {Tz} YES", "request_ip inet YES", $"created_at {Tz} NO",
            ]
        },
        {
            "refresh_tokens",
            [
                "id uuid NO", "customer_id uuid NO", "family_id uuid NO", "token_hash bytea NO", "device_id text NO",
                $"expires_at {Tz} NO", $"revoked_at {Tz} YES", "replaced_by_id uuid YES", $"created_at {Tz} NO",
            ]
        },
        {
            "customer_devices",
            [
                "id uuid NO", "customer_id uuid NO", "device_id_hash bytea NO", "platform text NO", "fcm_token text YES",
                $"last_seen_at {Tz} NO", $"created_at {Tz} NO",
            ]
        },
        {
            "admin_users",
            [
                "id uuid NO", "email text NO", "full_name text NO", "password_hash text NO", "totp_secret_encrypted text YES",
                "must_change_password boolean NO", "is_active boolean NO", "failed_login_count integer NO",
                $"lockout_until {Tz} YES", $"last_login_at {Tz} YES", $"created_at {Tz} NO", $"updated_at {Tz} NO",
            ]
        },
        {
            "admin_roles",
            ["id uuid NO", "name text NO", "description text YES", "is_system boolean NO", $"created_at {Tz} NO", $"updated_at {Tz} NO"]
        },
        { "admin_role_permissions", ["role_id uuid NO", "permission text NO"] },
        { "admin_user_roles", ["admin_user_id uuid NO", "role_id uuid NO"] },
        {
            "admin_refresh_tokens",
            [
                "id uuid NO", "admin_user_id uuid NO", "family_id uuid NO", "token_hash bytea NO", $"expires_at {Tz} NO",
                $"session_expires_at {Tz} NO", $"revoked_at {Tz} YES", "replaced_by_id uuid YES", $"created_at {Tz} NO",
            ]
        },
    };

    [Theory]
    [MemberData(nameof(ExpectedColumns))]
    public async Task IdentityTable_HasDocumentedColumns(string table, string[] expected)
    {
        var columns = await factory.QueryAsync(
            $"""
            SELECT column_name || ' ' || data_type || ' ' || is_nullable FROM information_schema.columns
            WHERE table_schema = 'identity' AND table_name = '{table}'
            """,
            r => r.GetString(0));

        columns.ShouldBe(expected, ignoreOrder: true);
    }

    [Fact]
    public async Task Coordinates_AreNumeric9Comma6_AndCountersDefaultToZero()
    {
        var precision = await factory.QueryAsync(
            """
            SELECT column_name || ' ' || numeric_precision || ',' || numeric_scale FROM information_schema.columns
            WHERE table_schema = 'identity' AND table_name = 'customer_addresses' AND data_type = 'numeric'
            """,
            r => r.GetString(0));
        precision.ShouldBe(["latitude 9,6", "longitude 9,6"], ignoreOrder: true);

        var defaults = await factory.QueryAsync(
            """
            SELECT table_name || '.' || column_name || '=' || column_default FROM information_schema.columns
            WHERE table_schema = 'identity' AND column_name IN ('attempts', 'failed_login_count', 'is_verified')
            """,
            r => r.GetString(0));
        defaults.ShouldBe(
            ["otp_challenges.attempts=0", "admin_users.failed_login_count=0", "customers.failed_login_count=0", "customers.is_verified=false"],
            ignoreOrder: true);
    }

    [Fact]
    public async Task CheckConstraints_MatchDesign()
    {
        var checks = (await factory.QueryAsync(
            """
            SELECT con.conname, pg_get_constraintdef(con.oid) FROM pg_constraint con
            JOIN pg_namespace ns ON ns.oid = con.connamespace
            WHERE ns.nspname = 'identity' AND con.contype = 'c'
            """,
            r => (Name: r.GetString(0), Definition: r.GetString(1))))
            .ToDictionary(c => c.Name, c => c.Definition);

        checks.Keys.ShouldBe(
            [
                "ck_customers_status", "ck_customers_signup_channel", "ck_customers_verified", "ck_customers_password_set",
                "ck_customer_addresses_coordinates", "ck_customer_devices_platform",
            ],
            ignoreOrder: true);
        foreach (var value in new[] { "Active", "Blocked", "PendingDeletion", "Deleted" })
        {
            checks["ck_customers_status"].ShouldContain($"'{value}'");
        }

        checks["ck_customers_signup_channel"].ShouldContain("'App'");
        checks["ck_customers_signup_channel"].ShouldContain("'Web'");
        checks["ck_customer_devices_platform"].ShouldContain("'iOS'");
        checks["ck_customer_addresses_coordinates"].ShouldContain("latitude IS NULL");
        checks["ck_customers_verified"].ShouldBe("CHECK ((is_verified = (verified_at IS NOT NULL)))");
        checks["ck_customers_password_set"].ShouldBe("CHECK (((password_hash IS NULL) = (password_set_at IS NULL)))");
    }

    [Fact]
    public async Task CheckConstraints_RejectInvalidValues()
    {
        await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.ExecuteAsync(
            $"""
            INSERT INTO identity.customers (id, phone_e164, status, signup_channel, created_at, updated_at)
            VALUES ('{Guid.CreateVersion7()}', '+20100{Random.Shared.Next(1_000_000, 9_999_999)}', 'Frozen', 'App', now(), now())
            """));
    }

    [Fact]
    public async Task Indexes_MatchDesign()
    {
        var indexes = (await factory.QueryAsync(
            "SELECT indexname, indexdef FROM pg_indexes WHERE schemaname = 'identity'",
            r => (Name: r.GetString(0), Definition: r.GetString(1))))
            .ToDictionary(i => i.Name, i => i.Definition);

        var expected = new Dictionary<string, string>
        {
            ["pk_customers"] = "UNIQUE INDEX pk_customers ON identity.customers USING btree (id)",
            ["ix_customers_phone_e164"] = "UNIQUE INDEX ix_customers_phone_e164 ON identity.customers USING btree (phone_e164)",
            ["ix_customers_status_deletion_requested_at"] = "USING btree (status, deletion_requested_at)",
            ["pk_customer_addresses"] = "USING btree (id)",
            ["ix_customer_addresses_customer_id"] = "USING btree (customer_id)",
            ["ux_customer_addresses_default"] = "UNIQUE INDEX ux_customer_addresses_default ON identity.customer_addresses USING btree (customer_id) WHERE is_default",
            ["pk_otp_challenges"] = "USING btree (id)",
            ["ix_otp_challenges_phone_e164_created_at"] = "USING btree (phone_e164, created_at)",
            ["pk_refresh_tokens"] = "USING btree (id)",
            ["ix_refresh_tokens_customer_id"] = "USING btree (customer_id)",
            ["ix_refresh_tokens_family_id"] = "USING btree (family_id)",
            ["ix_refresh_tokens_token_hash"] = "UNIQUE INDEX ix_refresh_tokens_token_hash ON identity.refresh_tokens USING btree (token_hash)",
            ["pk_customer_devices"] = "USING btree (id)",
            ["ix_customer_devices_customer_id_device_id_hash"] = "UNIQUE INDEX ix_customer_devices_customer_id_device_id_hash ON identity.customer_devices USING btree (customer_id, device_id_hash)",
            ["ix_customer_devices_device_id_hash"] = "USING btree (device_id_hash)",
            ["ix_customer_devices_fcm_token"] = "USING btree (fcm_token)",
            ["pk_admin_users"] = "USING btree (id)",
            ["ix_admin_users_email"] = "UNIQUE INDEX ix_admin_users_email ON identity.admin_users USING btree (email)",
            ["pk_admin_roles"] = "USING btree (id)",
            ["ux_admin_roles_name_lower"] = "UNIQUE INDEX ux_admin_roles_name_lower ON identity.admin_roles USING btree (lower(name))",
            ["pk_admin_role_permissions"] = "USING btree (role_id, permission)",
            ["pk_admin_user_roles"] = "USING btree (admin_user_id, role_id)",
            ["ix_admin_user_roles_role_id"] = "USING btree (role_id)",
            ["pk_admin_refresh_tokens"] = "USING btree (id)",
            ["ix_admin_refresh_tokens_admin_user_id"] = "USING btree (admin_user_id)",
            ["ix_admin_refresh_tokens_family_id"] = "USING btree (family_id)",
            ["ix_admin_refresh_tokens_token_hash"] = "UNIQUE INDEX ix_admin_refresh_tokens_token_hash ON identity.admin_refresh_tokens USING btree (token_hash)",
        };

        indexes.Keys.ShouldBe(expected.Keys, ignoreOrder: true);
        foreach (var (name, definition) in expected)
        {
            indexes[name].ShouldContain(definition, customMessage: name);
        }
    }

    [Fact]
    public async Task ForeignKeys_StayInsideTheIdentitySchema_WithDocumentedDeleteRules()
    {
        var foreignKeys = await factory.QueryAsync(
            """
            SELECT src.relname || '.' || a.attname || '->' || tns.nspname || '.' || tgt.relname || ' ' || con.confdeltype::text
            FROM pg_constraint con
            JOIN pg_class src ON src.oid = con.conrelid
            JOIN pg_namespace sns ON sns.oid = src.relnamespace
            JOIN pg_class tgt ON tgt.oid = con.confrelid
            JOIN pg_namespace tns ON tns.oid = tgt.relnamespace
            JOIN pg_attribute a ON a.attrelid = con.conrelid AND a.attnum = con.conkey[1]
            WHERE con.contype = 'f' AND (sns.nspname = 'identity' OR tns.nspname = 'identity')
            """,
            r => r.GetString(0));

        // confdeltype: c = cascade, r = restrict.
        foreignKeys.ShouldBe(
            [
                "customer_addresses.customer_id->identity.customers c",
                "refresh_tokens.customer_id->identity.customers c",
                "customer_devices.customer_id->identity.customers c",
                "admin_role_permissions.role_id->identity.admin_roles c",
                "admin_user_roles.admin_user_id->identity.admin_users c",
                "admin_user_roles.role_id->identity.admin_roles r", // restrict: a role in use cannot be deleted (admin.role_in_use)
                "admin_refresh_tokens.admin_user_id->identity.admin_users c",
            ],
            ignoreOrder: true);
    }

    [Fact]
    public void AdminUsersAndRoles_UseXminAsConcurrencyToken()
    {
        var options = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(options, "Host=localhost;Database=model_only");
        using var context = new ZebdaDbContext(options.Options);

        foreach (var type in new[] { typeof(AdminUser), typeof(AdminRole) })
        {
            var xmin = context.Model.FindEntityType(type)!.FindProperty("xmin");
            xmin.ShouldNotBeNull();
            xmin.IsConcurrencyToken.ShouldBeTrue();
            xmin.GetColumnName().ShouldBe("xmin");
            xmin.ClrType.ShouldBe(typeof(uint));
        }

        context.Model.GetEntityTypes()
            .Where(e => e.ClrType.Namespace == typeof(Customer).Namespace)
            .ShouldAllBe(e => e.GetSchema() == "identity");
    }
}
