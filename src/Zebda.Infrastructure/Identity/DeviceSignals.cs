using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity;

/// <summary><see cref="IDeviceSignals"/>: the session is a refresh-token family, which knows its device id.</summary>
internal sealed class DeviceSignals(ZebdaDbContext dbContext, IRefreshTokenRepository refreshTokens, ITokenHasher tokenHasher) : IDeviceSignals
{
    public async Task<SessionDevice> GetSessionDeviceAsync(Guid customerId, Guid sessionId, CancellationToken cancellationToken)
    {
        var deviceId = await refreshTokens.GetFamilyDeviceIdAsync(customerId, sessionId, cancellationToken);

        // Before hashing: the hash of an empty text is a value like any other, and all these people would seem to share one phone.
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return new SessionDevice(null, null);
        }

        var hash = tokenHasher.Hash(deviceId);
        var platform = await dbContext.CustomerDevices.AsNoTracking()
            .Where(d => d.CustomerId == customerId && d.DeviceIdHash == hash)
            .Select(d => (DevicePlatform?)d.Platform)
            .FirstOrDefaultAsync(cancellationToken);
        return new SessionDevice(Convert.ToHexStringLower(hash), platform is { } known ? PushTokenDirectory.ToKind(known) : null);
    }
}
