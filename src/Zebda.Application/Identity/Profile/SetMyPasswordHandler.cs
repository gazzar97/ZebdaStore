using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Auth;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Profile;

/// <summary>
/// <c>PUT /me/password</c> (D-055, docs/06 §2.2): creates, resets or changes the password under the customer row lock.
/// The current password is required only when one exists and the session is not OTP-fresh; a wrong one counts toward
/// the password lockout. Every other refresh family of the customer is revoked; the calling session stays.
/// </summary>
internal sealed partial class SetMyPasswordHandler(
    IUnitOfWork unitOfWork,
    ICustomerRepository customers,
    IRefreshTokenRepository refreshTokens,
    IPasswordHasher passwordHasher,
    IOptions<CustomerPasswordOptions> passwordOptions,
    TimeProvider timeProvider,
    ILogger<SetMyPasswordHandler> logger) : ICommandHandler<SetMyPasswordCommand, Result>
{
    /// <summary>
    /// <c>true</c> when the session was started by OTP verify at most <paramref name="window"/> ago (inclusive) and not in
    /// the future.
    /// </summary>
    internal static bool IsOtpFresh(DateTimeOffset? otpSignedInAt, DateTimeOffset now, TimeSpan window) =>
        otpSignedInAt is { } signedInAt && now >= signedInAt && now - signedInAt <= window;

    public async Task<Result> HandleAsync(SetMyPasswordCommand command, CancellationToken cancellationToken)
    {
        var options = passwordOptions.Value;

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var customer = await customers.GetForUpdateAsync(command.CustomerId, cancellationToken);
        if (customer is null)
        {
            return IdentityErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var currentRequired = customer.PasswordHash is not null
            && !IsOtpFresh(command.OtpSignedInAt, now, TimeSpan.FromMinutes(options.OtpFreshMinutes));
        if (currentRequired)
        {
            if (string.IsNullOrEmpty(command.Request.CurrentPassword))
            {
                return IdentityErrors.CurrentPasswordRequired;
            }

            if (customer.IsLockedOut(now))
            {
                return IdentityErrors.CustomerLockedOut(customer.RemainingLockout(now));
            }

            var check = passwordHasher.Verify(customer.PasswordHash!, CustomerPassword.Normalize(command.Request.CurrentPassword));
            if (check == PasswordCheck.Failed)
            {
                var lockedNow = customer.RecordFailedLogin(now, options.MaxFailures, TimeSpan.FromMinutes(options.LockoutMinutes));
                await unitOfWork.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                if (lockedNow)
                {
                    LogLockedOut(logger, customer.Id);
                    return IdentityErrors.CustomerLockedOut(customer.RemainingLockout(now));
                }

                return IdentityErrors.CurrentPasswordInvalid;
            }
        }

        customer.SetPassword(passwordHasher.Hash(CustomerPassword.Normalize(command.Request.NewPassword)), now);
        await refreshTokens.RevokeOthersAsync(customer.Id, command.SessionId, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogPasswordSet(logger, customer.Id);
        return Result.Success();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Customer {CustomerId} locked out after repeated wrong current passwords")]
    private static partial void LogLockedOut(ILogger logger, Guid customerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Customer {CustomerId} set a password; other sessions revoked")]
    private static partial void LogPasswordSet(ILogger logger, Guid customerId);
}
