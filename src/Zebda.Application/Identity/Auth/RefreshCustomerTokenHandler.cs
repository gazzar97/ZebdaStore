using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Auth;

/// <summary>
/// <c>POST /auth/token/refresh</c>: rotation with strict reuse detection (no grace period) — a rotated token
/// presented again revokes the whole family (docs/06 §2.1, AUTH-07).
/// </summary>
internal sealed partial class RefreshCustomerTokenHandler(
    IUnitOfWork unitOfWork,
    IRefreshTokenRepository refreshTokens,
    ICustomerRepository customers,
    ITokenHasher tokenHasher,
    IRefreshTokenGenerator refreshTokenGenerator,
    IAccessTokenIssuer accessTokenIssuer,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider,
    ILogger<RefreshCustomerTokenHandler> logger) : ICommandHandler<RefreshTokenRequest, Result<CustomerAuthResponse>>
{
    public async Task<Result<CustomerAuthResponse>> HandleAsync(RefreshTokenRequest command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var token = await refreshTokens.GetByHashForUpdateAsync(tokenHasher.Hash(command.RefreshToken), cancellationToken);
        if (token is null)
        {
            return IdentityErrors.RefreshInvalid;
        }

        var now = timeProvider.GetUtcNow();
        if (token.WasRotated)
        {
            await refreshTokens.RevokeFamilyAsync(token.CustomerId, token.FamilyId, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            LogReuseDetected(logger, token.FamilyId);
            return IdentityErrors.RefreshInvalid;
        }

        if (!token.IsActive(now) || !string.Equals(token.DeviceId, command.DeviceId, StringComparison.Ordinal))
        {
            return IdentityErrors.RefreshInvalid;
        }

        var customer = await customers.GetByIdAsync(token.CustomerId, cancellationToken);
        if (customer is null || customer.Status is not (CustomerStatus.Active or CustomerStatus.Blocked))
        {
            await refreshTokens.RevokeFamilyAsync(token.CustomerId, token.FamilyId, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return IdentityErrors.RefreshInvalid;
        }

        if (customer.Status == CustomerStatus.Blocked)
        {
            await refreshTokens.RevokeFamilyAsync(token.CustomerId, token.FamilyId, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return IdentityErrors.CustomerBlocked;
        }

        var refreshToken = refreshTokenGenerator.Generate();
        var next = token.Rotate(tokenHasher.Hash(refreshToken), now, TimeSpan.FromDays(jwtOptions.Value.CustomerRefreshTokenDays));
        refreshTokens.Add(next);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var access = accessTokenIssuer.IssueCustomer(customer.Id, token.FamilyId);
        return new CustomerAuthResponse(
            access.Token,
            access.ExpiresAt.UtcDateTime,
            refreshToken,
            next.ExpiresAt.UtcDateTime,
            new AuthCustomer(customer.Id, customer.FullName, customer.ProfileComplete, IsNew: false, customer.PasswordSet));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token reuse detected; family {FamilyId} revoked")]
    private static partial void LogReuseDetected(ILogger logger, Guid familyId);
}
