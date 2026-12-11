using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Identity.Abstractions;
using Zebda.Infrastructure.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 16: role and bootstrap-admin seeding on a pristine database.</summary>
[Collection(ApiCollection.Name)]
public class IdentitySeedTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>docs/09 §2, hard-coded on purpose so the seeded matrix is checked against the document.</summary>
    private static readonly Dictionary<string, string[]> Matrix = new()
    {
        ["SuperAdmin"] =
        [
            "catalog.read", "catalog.write", "catalog.pricing", "catalog.stock", "orders.read", "orders.status", "orders.cancel",
            "customers.read", "customers.pii", "customers.manage", "rewards.adjust", "marketing.read", "marketing.write",
            "marketing.publish", "reports.read", "reports.export", "settings.read", "settings.write", "admins.manage", "audit.read",
        ],
        ["CatalogManager"] = ["catalog.read", "catalog.write", "catalog.pricing", "catalog.stock", "reports.read", "settings.read"],
        ["OrdersManager"] =
        [
            "catalog.read", "catalog.stock", "orders.read", "orders.status", "orders.cancel", "customers.read", "customers.pii",
            "customers.manage", "reports.read", "settings.read",
        ],
        ["MarketingManager"] =
        [
            "catalog.read", "orders.read", "customers.read", "rewards.adjust", "marketing.read", "marketing.write",
            "marketing.publish", "reports.read", "reports.export", "settings.read",
        ],
    };

    private async Task<string> FreshDatabaseAsync(string name)
    {
        var connectionString = await factory.CreateDatabaseAsync(name);
        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        await db.Database.MigrateAsync(Ct);
        return connectionString;
    }

    private async Task SeedAsync(string connectionString, BootstrapAdminOptions bootstrap, ILogger<IdentitySeeder>? logger = null)
    {
        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        var seeder = new IdentitySeeder(
            db,
            factory.Services.GetRequiredService<IPasswordHasher>(),
            Options.Create(bootstrap),
            TimeProvider.System,
            logger ?? NullLogger<IdentitySeeder>.Instance);
        await seeder.SeedAsync(Ct);
    }

    private static BootstrapAdminOptions Bootstrap(string email = "Owner@Zebda.Test") =>
        new() { Email = email, FullName = "صاحب المتجر", Password = "Initial-Pass-2026" };

    private static async Task<Dictionary<string, string[]>> RolesAsync(ZebdaDbContext db) =>
        (await db.AdminRoles.Include(r => r.Permissions).ToListAsync(Ct))
            .ToDictionary(r => r.Name, r => r.Permissions.Select(p => p.Permission).OrderBy(p => p, StringComparer.Ordinal).ToArray());

    [Fact]
    public async Task EmptyDatabase_GetsSystemRolesWithTheDocumentedMatrix_AndOneBootstrapSuperAdmin()
    {
        var connectionString = await FreshDatabaseAsync("seed_empty");

        await SeedAsync(connectionString, Bootstrap());

        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        var roles = await RolesAsync(db);
        roles.Keys.ShouldBe(Matrix.Keys, ignoreOrder: true);
        foreach (var (role, permissions) in Matrix)
        {
            roles[role].ShouldBe(permissions.Order(StringComparer.Ordinal).ToArray(), customMessage: role);
        }

        (await db.AdminRoles.AllAsync(r => r.IsSystem, Ct)).ShouldBeTrue();
        var admin = await db.AdminUsers.Include(a => a.Roles).SingleAsync(Ct);
        admin.Email.ShouldBe("owner@zebda.test");
        admin.IsActive.ShouldBeTrue();
        admin.MustChangePassword.ShouldBeTrue();
        admin.PasswordHash.ShouldNotContain("Initial-Pass-2026");
        admin.Roles.ShouldHaveSingleItem().RoleId.ShouldBe(await db.AdminRoles.Where(r => r.Name == "SuperAdmin").Select(r => r.Id).SingleAsync(Ct));
    }

    [Fact]
    public async Task SecondRun_ChangesNothing_AndExistingAdminPreventsBootstrap()
    {
        var connectionString = await FreshDatabaseAsync("seed_twice");
        await SeedAsync(connectionString, Bootstrap());
        var before = await SnapshotAsync(connectionString);

        await SeedAsync(connectionString, Bootstrap());
        await SeedAsync(connectionString, Bootstrap("another@zebda.test"));

        (await SnapshotAsync(connectionString)).ShouldBe(before);
    }

    [Fact]
    public async Task WithoutBootstrapSettings_OnlyRolesAreSeeded()
    {
        var connectionString = await FreshDatabaseAsync("seed_no_bootstrap");

        await SeedAsync(connectionString, new BootstrapAdminOptions());

        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        (await db.AdminRoles.CountAsync(Ct)).ShouldBe(4);
        (await db.AdminUsers.CountAsync(Ct)).ShouldBe(0);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(129)]
    public async Task BootstrapPasswordOfTheWrongLength_IsLoggedAndNoAdminIsCreated(int length)
    {
        var connectionString = await FreshDatabaseAsync("seed_bad_password_" + length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var logger = new CapturingLogger();

        await SeedAsync(connectionString, new BootstrapAdminOptions { Email = "owner@zebda.test", FullName = "صاحب المتجر", Password = new string('a', length) }, logger);

        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        (await db.AdminRoles.CountAsync(Ct)).ShouldBe(4);
        (await db.AdminUsers.CountAsync(Ct)).ShouldBe(0);
        logger.Entries.ShouldContain(e => e.Level == LogLevel.Error && e.Message.Contains("Identity:BootstrapAdmin:Password must be 12-128 characters", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CatalogueKeyMissingFromTheDatabase_IsAddedToSuperAdminOnly()
    {
        var connectionString = await FreshDatabaseAsync("seed_sync");
        await SeedAsync(connectionString, Bootstrap());
        await using (var db = ZebdaApiFactory.CreateDbContext(connectionString))
        {
            // Simulates a catalogue key added after the first deploy: no role holds it yet.
            await db.AdminRolePermissions.Where(p => p.Permission == "catalog.read").ExecuteDeleteAsync(Ct);
        }

        await SeedAsync(connectionString, Bootstrap());

        await using var check = ZebdaApiFactory.CreateDbContext(connectionString);
        var holders = await check.AdminRolePermissions.Where(p => p.Permission == "catalog.read")
            .Join(check.AdminRoles, p => p.RoleId, r => r.Id, (p, r) => r.Name).ToListAsync(Ct);
        holders.ShouldBe(["SuperAdmin"]);
    }

    [Fact]
    public async Task SharedTestDatabase_HasTheBootstrapAdmin()
    {
        await using var db = factory.CreateDbContext();
        var admin = await db.AdminUsers.SingleAsync(a => a.Email == ZebdaApiFactory.BootstrapEmail, Ct);
        admin.MustChangePassword.ShouldBeTrue();
    }

    private static async Task<string> SnapshotAsync(string connectionString)
    {
        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        var roles = await db.AdminRoles.Include(r => r.Permissions).OrderBy(r => r.Name).ToListAsync(Ct);
        var admins = await db.AdminUsers.Include(a => a.Roles).OrderBy(a => a.Email).ToListAsync(Ct);
        return string.Join(
            "|",
            roles.Select(r => $"{r.Id}:{r.Name}:{r.UpdatedAt:O}:{string.Join(',', r.Permissions.Select(p => p.Permission).Order(StringComparer.Ordinal))}")
                .Concat(admins.Select(a => $"{a.Id}:{a.Email}:{a.PasswordHash}:{string.Join(',', a.Roles.Select(r => r.RoleId))}")));
    }

    private sealed class CapturingLogger : ILogger<IdentitySeeder>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
