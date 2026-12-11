using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Admin;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Identity.Persistence;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity;

/// <summary>First Super Admin (section <c>Identity:BootstrapAdmin</c>); used only when no admin exists.</summary>
public sealed class BootstrapAdminOptions
{
    public const string SectionName = "Identity:BootstrapAdmin";

    public string? Email { get; set; }

    public string? FullName { get; set; }

    public string? Password { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(FullName) && !string.IsNullOrWhiteSpace(Password);

    /// <summary>Same length rule as an admin's own password change (12–128 characters).</summary>
    public bool HasValidPassword =>
        Password is { Length: >= ChangePasswordRequestValidator.MinLength and <= ChangePasswordRequestValidator.MaxLength };
}

/// <summary>
/// Idempotent identity seeding (docs/05 §7): missing system roles with the docs/09 §2 sets, <c>SuperAdmin</c>
/// synced to the full catalogue, and a bootstrap Super Admin (<c>must_change_password</c>) when no admin exists.
/// </summary>
public sealed partial class IdentitySeeder(
    ZebdaDbContext dbContext,
    IPasswordHasher passwordHasher,
    IOptions<BootstrapAdminOptions> bootstrapOptions,
    TimeProvider timeProvider,
    ILogger<IdentitySeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var lockKey = AdvisoryLocks.KeyOf("identity:seed");
        await dbContext.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({lockKey})", cancellationToken);

        var now = timeProvider.GetUtcNow();
        var roles = await dbContext.AdminRoles.Include(r => r.Permissions).ToListAsync(cancellationToken);
        foreach (var seeded in Permissions.SeededRoles)
        {
            var role = roles.FirstOrDefault(r => string.Equals(r.Name, seeded.Name, StringComparison.Ordinal));
            if (role is null)
            {
                role = AdminRole.Create(seeded.Name, seeded.Description, seeded.Permissions, isSystem: true, now);
                dbContext.AdminRoles.Add(role);
                roles.Add(role);
                LogRoleCreated(logger, seeded.Name);
            }
            else if (role.IsSuperAdmin && role.SyncPermissions(Permissions.AllKeys))
            {
                role.Touch(now);
                LogSuperAdminSynced(logger);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var bootstrap = bootstrapOptions.Value;
        if (bootstrap.IsConfigured && !bootstrap.HasValidPassword)
        {
            LogBootstrapPasswordInvalid(logger, ChangePasswordRequestValidator.MinLength, ChangePasswordRequestValidator.MaxLength);
        }
        else if (bootstrap.IsConfigured && !await dbContext.AdminUsers.AnyAsync(cancellationToken))
        {
            var superAdmin = roles.Single(r => r.IsSuperAdmin);
            var admin = AdminUser.Create(bootstrap.Email!, bootstrap.FullName!, passwordHasher.Hash(bootstrap.Password!), mustChangePassword: true, now);
            admin.AssignRoles([superAdmin.Id], now);
            dbContext.AdminUsers.Add(admin);
            await dbContext.SaveChangesAsync(cancellationToken);
            LogBootstrapAdmin(logger, admin.Id);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded system role {RoleName}")]
    private static partial void LogRoleCreated(ILogger logger, string roleName);

    [LoggerMessage(Level = LogLevel.Information, Message = "SuperAdmin permissions synced to the catalogue")]
    private static partial void LogSuperAdminSynced(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Identity:BootstrapAdmin:Password must be {MinLength}-{MaxLength} characters; the bootstrap Super Admin was not created")]
    private static partial void LogBootstrapPasswordInvalid(ILogger logger, int minLength, int maxLength);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap Super Admin {AdminUserId} created (must change password)")]
    private static partial void LogBootstrapAdmin(ILogger logger, Guid adminUserId);
}

/// <summary>Runs <see cref="IdentitySeeder"/> in the background with retries; never blocks start-up.</summary>
public sealed partial class IdentitySeedHostedService(
    IServiceProvider services,
    TimeProvider timeProvider,
    ILogger<IdentitySeedHostedService> logger) : BackgroundService
{
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(stoppingToken);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogSeedFailed(logger, ex, RetryDelay.TotalSeconds);
            }

            try
            {
                await Task.Delay(RetryDelay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identity seeding failed; retrying in {Seconds} s")]
    private static partial void LogSeedFailed(ILogger logger, Exception exception, double seconds);
}
