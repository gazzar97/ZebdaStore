using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Common;

namespace Zebda.Application.Identity.Auth;

/// <summary>
/// <c>POST /auth/logout</c>: revokes the calling session's family and clears the push token of that session's device
/// (<c>device_id_hash</c> = SHA-256 of the family's <c>device_id</c>, 06 §2.1, D-053) in one transaction; idempotent.
/// </summary>
internal sealed class LogoutHandler(
    IUnitOfWork unitOfWork,
    IRefreshTokenRepository refreshTokens,
    ICustomerRepository customers,
    ITokenHasher tokenHasher,
    TimeProvider timeProvider) : ICommandHandler<LogoutCommand, Result>
{
    public async Task<Result> HandleAsync(LogoutCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await refreshTokens.RevokeFamilyAsync(command.CustomerId, command.SessionId, timeProvider.GetUtcNow(), cancellationToken);

        var deviceId = await refreshTokens.GetFamilyDeviceIdAsync(command.CustomerId, command.SessionId, cancellationToken);
        if (deviceId is not null)
        {
            await customers.ClearFcmTokenOfDeviceAsync(command.CustomerId, tokenHasher.Hash(deviceId), cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
