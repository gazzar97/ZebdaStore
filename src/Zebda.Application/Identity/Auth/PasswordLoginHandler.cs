using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Auth;

/// <summary>
/// <c>POST /auth/password/login</c> (D-055, docs/06 §2.1). Under the per-phone lock and the customer row lock:
/// unknown phone or no password → dummy hash check + <c>auth.invalid_credentials</c>; lockout → <c>auth.locked_out</c>
/// (not checked, not counted); wrong password → counted (saved), the n-th starts the lockout; correct + blocked →
/// <c>customer.blocked</c>; correct → reset count, re-hash if needed, reactivate (D-033), new session.
/// </summary>
internal sealed partial class PasswordLoginHandler(
    IUnitOfWork unitOfWork,
    IPhoneLock phoneLock,
    ICustomerRepository customers,
    IPasswordHasher passwordHasher,
    CustomerDummyPasswordHash dummyHash,
    CustomerSessionStarter sessionStarter,
    IOptions<CustomerPasswordOptions> passwordOptions,
    TimeProvider timeProvider,
    ILogger<PasswordLoginHandler> logger) : ICommandHandler<PasswordLoginRequest, Result<CustomerAuthResponse>>
{
    public async Task<Result<CustomerAuthResponse>> HandleAsync(PasswordLoginRequest command, CancellationToken cancellationToken)
    {
        var parsed = PhoneNumber.Parse(command.Phone);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var password = CustomerPassword.Normalize(command.Password);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await phoneLock.LockAsync(parsed.Value.E164, cancellationToken);
        var customer = await customers.GetByPhoneWithDevicesForUpdateAsync(parsed.Value.E164, cancellationToken);
        if (customer?.PasswordHash is not { } passwordHash)
        {
            passwordHasher.Verify(dummyHash.Value, password);
            return IdentityErrors.InvalidCredentials;
        }

        var now = timeProvider.GetUtcNow();
        if (customer.IsLockedOut(now))
        {
            return IdentityErrors.CustomerLockedOut(customer.RemainingLockout(now));
        }

        var check = passwordHasher.Verify(passwordHash, password);
        if (check == PasswordCheck.Failed)
        {
            var options = passwordOptions.Value;
            var lockedNow = customer.RecordFailedLogin(now, options.MaxFailures, TimeSpan.FromMinutes(options.LockoutMinutes));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            if (lockedNow)
            {
                LogLockedOut(logger, customer.Id);
                return IdentityErrors.CustomerLockedOut(customer.RemainingLockout(now));
            }

            return IdentityErrors.InvalidCredentials;
        }

        if (customer.Status == CustomerStatus.Blocked)
        {
            return IdentityErrors.CustomerBlocked;
        }

        if (check == PasswordCheck.SuccessRehashNeeded)
        {
            customer.RehashPassword(passwordHasher.Hash(password), now);
        }

        customer.RecordSuccessfulLogin();
        customer.ReactivateOnLogin(now);
        var session = sessionStarter.Start(customer, command.DeviceId, command.Platform, now);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return sessionStarter.Complete(customer, session, isNew: false, CustomerSignInMethod.Password);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Customer {CustomerId} locked out after repeated wrong passwords")]
    private static partial void LogLockedOut(ILogger logger, Guid customerId);
}
