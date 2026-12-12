using Zebda.Application.Identity.Abstractions;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity.Persistence;

/// <summary>Transaction-scoped PostgreSQL advisory locks (<c>pg_advisory_xact_lock</c>), keyed by a hash of a name.</summary>
internal sealed class AdvisoryLocks(ZebdaDbContext dbContext) : IPhoneLock, IAdminManagersLock
{
    public Task LockAsync(string phoneE164, CancellationToken cancellationToken) => AcquireAsync("identity:phone:" + phoneE164, cancellationToken);

    public Task LockAsync(CancellationToken cancellationToken) => AcquireAsync("identity:admin-managers", cancellationToken);

    internal static long KeyOf(string name) => AdvisoryLockKeys.KeyOf(name);

    internal Task AcquireAsync(string name, CancellationToken cancellationToken) => AdvisoryLockKeys.AcquireAsync(dbContext, name, cancellationToken);
}
