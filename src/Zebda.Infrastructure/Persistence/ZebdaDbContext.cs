using Microsoft.EntityFrameworkCore;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Platform;

namespace Zebda.Infrastructure.Persistence;

/// <summary>The single EF Core unit of work. Each module's tables live in their own schema.</summary>
public class ZebdaDbContext : DbContext
{
    public ZebdaDbContext(DbContextOptions<ZebdaDbContext> options)
        : base(options)
    {
    }

    /// <summary>For derived contexts (tests).</summary>
    protected ZebdaDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<IdempotencyRecord> IdempotencyKeys => Set<IdempotencyRecord>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();

    public DbSet<CustomerDevice> CustomerDevices => Set<CustomerDevice>();

    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    public DbSet<AdminRole> AdminRoles => Set<AdminRole>();

    public DbSet<AdminRolePermission> AdminRolePermissions => Set<AdminRolePermission>();

    public DbSet<AdminUserRole> AdminUserRoles => Set<AdminUserRole>();

    public DbSet<AdminRefreshToken> AdminRefreshTokens => Set<AdminRefreshToken>();

    /// <summary>Npgsql settings shared by the application, design-time tooling and tests.</summary>
    public static DbContextOptionsBuilder ConfigureNpgsql(DbContextOptionsBuilder builder, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(Schemas.MigrationsHistoryTable, Schemas.Platform))
            .UseSnakeCaseNamingConvention();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ZebdaDbContext).Assembly);
    }
}
