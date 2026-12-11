using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Abstractions;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity.Persistence;

/// <summary>Transaction-scoped PostgreSQL advisory locks (<c>pg_advisory_xact_lock</c>), keyed by a hash of a name.</summary>
internal sealed class AdvisoryLocks(ZebdaDbContext dbContext) : IPhoneLock, IAdminManagersLock
{
    public Task LockAsync(string phoneE164, CancellationToken cancellationToken) => AcquireAsync("identity:phone:" + phoneE164, cancellationToken);

    public Task LockAsync(CancellationToken cancellationToken) => AcquireAsync("identity:admin-managers", cancellationToken);

    internal static long KeyOf(string name) =>
        BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(name)));

    internal async Task AcquireAsync(string name, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Advisory locks are transaction-scoped; begin a transaction first.");
        }

        var key = KeyOf(name);
        await dbContext.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({key})", cancellationToken);
    }
}
