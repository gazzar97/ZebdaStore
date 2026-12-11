using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Common;

namespace Zebda.Application.Identity.Auth;

/// <summary><c>POST /auth/logout</c>: revokes the calling session's family; idempotent.</summary>
internal sealed class LogoutHandler(IRefreshTokenRepository refreshTokens, TimeProvider timeProvider)
    : ICommandHandler<LogoutCommand, Result>
{
    public async Task<Result> HandleAsync(LogoutCommand command, CancellationToken cancellationToken)
    {
        await refreshTokens.RevokeFamilyAsync(command.CustomerId, command.SessionId, timeProvider.GetUtcNow(), cancellationToken);
        return Result.Success();
    }
}
