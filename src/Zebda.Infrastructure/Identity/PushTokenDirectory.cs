using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity;

/// <summary>
/// <see cref="IPushTokenDirectory"/> over <c>identity.customer_devices</c> (04 §4.10). The platform is mapped by name
/// (<see cref="DevicePlatform"/> → <see cref="DevicePlatformKind"/>), pinned by a parity test.
/// </summary>
internal sealed class PushTokenDirectory(ZebdaDbContext dbContext) : IPushTokenDirectory
{
    public async Task<IReadOnlyList<PushTarget>> GetTokensAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.CustomerDevices.AsNoTracking()
            .Where(d => d.CustomerId == customerId && d.FcmToken != null)
            .OrderBy(d => d.CreatedAt)
            .ThenBy(d => d.Id)
            .Select(d => new { d.Id, d.FcmToken, d.Platform })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new PushTarget(r.Id, r.FcmToken!, ToKind(r.Platform))).ToList();
    }

    public async Task RemoveTokenAsync(string token, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        await dbContext.CustomerDevices
            .Where(d => d.FcmToken == token)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.FcmToken, (string?)null), cancellationToken);
    }

    /// <summary>By name, so a reordered enum cannot map to another platform; an unknown name throws.</summary>
    public static DevicePlatformKind ToKind(DevicePlatform platform) => Enum.Parse<DevicePlatformKind>(platform.ToString());
}
