using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zebda.Application.Platform.Settings;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform.Settings;

/// <summary>
/// <c>platform.app_settings</c> rows with optimistic concurrency on <c>xmin</c>: version 0 inserts (a concurrent insert
/// loses on the PK), any other version must match the stored row.
/// </summary>
internal sealed class SettingsStore(ZebdaDbContext dbContext, TimeProvider timeProvider) : ISettingsStore
{
    public async Task<StoredSetting?> GetAsync(string key, CancellationToken cancellationToken)
    {
        var row = await dbContext.AppSettings.AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => new { s.Value, s.UpdatedAt, Version = EF.Property<uint>(s, RowVersion.PropertyName) })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : new StoredSetting(row.Value, row.Version, row.UpdatedAt);
    }

    public async Task<StoredSetting?> SaveAsync(string key, string json, uint expectedVersion, Guid adminUserId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        AppSetting setting;
        if (expectedVersion == 0)
        {
            setting = new AppSetting { Key = key };
            dbContext.AppSettings.Add(setting);
        }
        else
        {
            var existing = await dbContext.AppSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
            if (existing is null)
            {
                return null;
            }

            setting = existing;
            dbContext.Entry(setting).Property(RowVersion.PropertyName).OriginalValue = expectedVersion;
        }

        setting.Value = json;
        setting.UpdatedByAdminId = adminUserId;
        setting.UpdatedAt = now;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            Discard(setting);
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            Discard(setting);
            return null;
        }

        var version = (uint)dbContext.Entry(setting).Property(RowVersion.PropertyName).CurrentValue!;
        return new StoredSetting(setting.Value, version, setting.UpdatedAt);
    }

    /// <summary>Drops the failed row and the audit entry the interceptor wrote for it, so later saves do not retry them.</summary>
    private void Discard(AppSetting setting)
    {
        dbContext.Entry(setting).State = EntityState.Detached;
        foreach (var audit in dbContext.ChangeTracker.Entries<AuditLog>().Where(e => e.State == EntityState.Added && e.Entity.EntityId == setting.Key).ToList())
        {
            audit.State = EntityState.Detached;
        }
    }
}
