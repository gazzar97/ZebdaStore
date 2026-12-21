using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.AdminCustomers;

/// <summary>
/// Admin block/unblock (06 §3.4, 05 §3.1 "Status writers and locks", D-054). Read the phone without tracking → begin
/// the transaction → per-phone advisory lock (<see cref="IPhoneLock"/>, the key OTP verify, password sign-in and the
/// anonymisation job take) → re-read the customer under its row lock (phone lock first, then row lock: the order of
/// password sign-in) → domain change → save (the interceptor writes the <c>customer.update</c> audit row) → commit.
/// Nothing is read for the decision before the lock (P1 F3 caveat), so a block can never overwrite a
/// <c>PendingDeletion</c>/<c>Deleted</c> written concurrently.
/// </summary>
internal abstract class CustomerStatusHandler(
    ICustomerRepository customers,
    IPhoneLock phoneLock,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    protected async Task<Result> ExecuteAsync(
        Guid customerId,
        Func<Customer, DateTimeOffset, Result<bool>> change,
        Func<Customer, DateTimeOffset, CancellationToken, Task>? afterChange,
        CancellationToken cancellationToken)
    {
        var phone = await customers.GetPhoneAsync(customerId, cancellationToken);
        if (phone is null)
        {
            return IdentityErrors.NotFound;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await phoneLock.LockAsync(phone, cancellationToken);
        var customer = await customers.GetForUpdateAsync(customerId, cancellationToken);
        if (customer is null)
        {
            return IdentityErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var changed = change(customer, now);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        if (changed.Value)
        {
            if (afterChange is not null)
            {
                await afterChange(customer, now, cancellationToken);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>
/// <c>POST /admin/customers/{id}/block</c>: <c>Active → Blocked</c> and every refresh token revoked (the app is signed out
/// at its next refresh; customer endpoints already answer <c>403 customer.blocked</c>). Push tokens and open orders are
/// left unchanged (06 §2.1, §3.4; D-053, D-054).
/// </summary>
internal sealed class AdminBlockCustomerHandler(
    ICustomerRepository customers,
    IRefreshTokenRepository refreshTokens,
    IPhoneLock phoneLock,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : CustomerStatusHandler(customers, phoneLock, unitOfWork, timeProvider), ICommandHandler<AdminBlockCustomerCommand, Result>
{
    public Task<Result> HandleAsync(AdminBlockCustomerCommand command, CancellationToken cancellationToken)
    {
        var reason = command.Request.Reason ?? throw new InvalidOperationException("The validator guarantees a reason.");
        return ExecuteAsync(
            command.CustomerId,
            (customer, now) => customer.Block(reason, now),
            (customer, now, ct) => refreshTokens.RevokeAllAsync(customer.Id, now, ct),
            cancellationToken);
    }
}

/// <summary><c>POST /admin/customers/{id}/unblock</c>: <c>Blocked → Active</c>, reason cleared.</summary>
internal sealed class AdminUnblockCustomerHandler(
    ICustomerRepository customers,
    IPhoneLock phoneLock,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : CustomerStatusHandler(customers, phoneLock, unitOfWork, timeProvider), ICommandHandler<AdminUnblockCustomerCommand, Result>
{
    public Task<Result> HandleAsync(AdminUnblockCustomerCommand command, CancellationToken cancellationToken) =>
        ExecuteAsync(command.CustomerId, (customer, now) => customer.Unblock(now), afterChange: null, cancellationToken);
}
