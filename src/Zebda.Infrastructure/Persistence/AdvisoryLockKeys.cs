using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace Zebda.Infrastructure.Persistence;

/// <summary>Transaction-scoped PostgreSQL advisory locks (<c>pg_advisory_xact_lock</c>) keyed by a hash of a name.</summary>
internal static class AdvisoryLockKeys
{
    public static long KeyOf(string name) =>
        BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(name)));

    /// <summary>Blocks until the lock is held; released at commit/rollback.</summary>
    public static async Task AcquireAsync(ZebdaDbContext dbContext, string name, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Advisory locks are transaction-scoped; begin a transaction first.");
        }

        var key = KeyOf(name);
        await dbContext.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({key})", cancellationToken);
    }
}
