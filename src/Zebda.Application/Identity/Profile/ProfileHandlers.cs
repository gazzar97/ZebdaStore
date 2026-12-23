using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Auth;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Profile;

internal sealed class GetMeHandler(ICustomerRepository customers, IRewardCreditReader credit) : IQueryHandler<GetMeQuery, Result<MeResponse>>
{
    public async Task<Result<MeResponse>> HandleAsync(GetMeQuery query, CancellationToken cancellationToken)
    {
        var customer = await customers.GetByIdAsync(query.CustomerId, cancellationToken);
        return customer is null
            ? IdentityErrors.NotFound
            : MeResponse.From(customer, await credit.GetBalanceAsync(customer.Id, cancellationToken));
    }
}

internal sealed class UpdateMeHandler(
    ICustomerRepository customers, IRewardCreditReader credit, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    : ICommandHandler<UpdateMeCommand, Result<MeResponse>>
{
    public async Task<Result<MeResponse>> HandleAsync(UpdateMeCommand command, CancellationToken cancellationToken)
    {
        var customer = await customers.GetByIdAsync(command.CustomerId, cancellationToken);
        if (customer is null)
        {
            return IdentityErrors.NotFound;
        }

        customer.UpdateProfile(command.Request.FullName, command.Request.Email, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return MeResponse.From(customer, await credit.GetBalanceAsync(customer.Id, cancellationToken));
    }
}

/// <summary><c>DELETE /me</c>: locks the customer row, asks every <see cref="IAccountDeletionBlocker"/>, then PendingDeletion, revokes sessions and push tokens.</summary>
internal sealed class DeleteMeHandler(
    ICustomerRepository customers,
    IRefreshTokenRepository refreshTokens,
    IEnumerable<IAccountDeletionBlocker> blockers,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<DeleteMeCommand, Result>
{
    public async Task<Result> HandleAsync(DeleteMeCommand command, CancellationToken cancellationToken)
    {
        // P1 F7: lock the customer row first, then ask the blockers inside the same transaction, so a concurrent checkout
        // (which locks the same row before inserting its order) either commits first or sees PendingDeletion.
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var customer = await customers.GetWithDevicesForUpdateAsync(command.CustomerId, cancellationToken);
        if (customer is null)
        {
            return IdentityErrors.NotFound;
        }

        foreach (var blocker in blockers)
        {
            if (await blocker.IsBlockingAsync(command.CustomerId, cancellationToken))
            {
                return IdentityErrors.DeletionBlocked;
            }
        }

        var now = timeProvider.GetUtcNow();
        var result = customer.RequestDeletion(now);
        if (result.IsFailure)
        {
            return result;
        }

        await refreshTokens.RevokeAllAsync(customer.Id, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

internal sealed class ListAddressesHandler(ICustomerRepository customers)
    : IQueryHandler<ListAddressesQuery, Result<IReadOnlyList<AddressResponse>>>
{
    public async Task<Result<IReadOnlyList<AddressResponse>>> HandleAsync(ListAddressesQuery query, CancellationToken cancellationToken)
    {
        var customer = await customers.GetWithAddressesAsync(query.CustomerId, cancellationToken);
        if (customer is null)
        {
            return IdentityErrors.NotFound;
        }

        IReadOnlyList<AddressResponse> items = customer.Addresses
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Select(AddressResponse.From)
            .ToList();
        return Result.Success(items);
    }
}

/// <summary>Shared flow of the address commands: lock the customer, apply, keep the partial unique default index happy.</summary>
internal abstract class AddressCommandHandlerBase(ICustomerRepository customers, IUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    protected async Task<Result<T>> ExecuteAsync<T>(Guid customerId, Func<Customer, DateTimeOffset, Result<T>> change, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var customer = await customers.GetWithAddressesForUpdateAsync(customerId, cancellationToken);
        if (customer is null)
        {
            return IdentityErrors.NotFound;
        }

        var previousDefault = customer.DefaultAddress?.Id;
        var result = change(customer, timeProvider.GetUtcNow());
        if (result.IsFailure)
        {
            return result;
        }

        if (previousDefault is not null && customer.DefaultAddress?.Id != previousDefault)
        {
            // The partial unique index (customer_id) WHERE is_default is checked per row: unset first.
            await customers.ClearDefaultAddressAsync(customerId, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}

internal sealed class CreateAddressHandler(ICustomerRepository customers, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    : AddressCommandHandlerBase(customers, unitOfWork, timeProvider), ICommandHandler<CreateAddressCommand, Result<AddressResponse>>
{
    public Task<Result<AddressResponse>> HandleAsync(CreateAddressCommand command, CancellationToken cancellationToken) =>
        ExecuteAsync(
            command.CustomerId,
            (customer, now) => Map(customer.AddAddress(command.Request.ToDetails(), command.Request.IsDefault, now)),
            cancellationToken);

    internal static Result<AddressResponse> Map(Result<CustomerAddress> result) =>
        result.IsSuccess ? AddressResponse.From(result.Value) : result.Error;
}

internal sealed class UpdateAddressHandler(ICustomerRepository customers, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    : AddressCommandHandlerBase(customers, unitOfWork, timeProvider), ICommandHandler<UpdateAddressCommand, Result<AddressResponse>>
{
    public Task<Result<AddressResponse>> HandleAsync(UpdateAddressCommand command, CancellationToken cancellationToken) =>
        ExecuteAsync(
            command.CustomerId,
            (customer, now) => CreateAddressHandler.Map(customer.UpdateAddress(command.AddressId, command.Request.ToDetails(), command.Request.IsDefault, now)),
            cancellationToken);
}

internal sealed class DeleteAddressHandler(ICustomerRepository customers, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    : AddressCommandHandlerBase(customers, unitOfWork, timeProvider), ICommandHandler<DeleteAddressCommand, Result>
{
    public async Task<Result> HandleAsync(DeleteAddressCommand command, CancellationToken cancellationToken)
    {
        var result = await ExecuteAsync(
            command.CustomerId,
            (customer, now) =>
            {
                var removed = customer.RemoveAddress(command.AddressId, now);
                return removed.IsSuccess ? Result.Success(true) : Result.Failure<bool>(removed.Error);
            },
            cancellationToken);
        return result.IsSuccess ? Result.Success() : result.Error;
    }
}

/// <summary><c>PUT /me/devices/current</c>: upsert by (customer, SHA-256(deviceId)); a push token belongs to one account.</summary>
internal sealed class RegisterDeviceHandler(
    ICustomerRepository customers,
    ITokenHasher tokenHasher,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RegisterDeviceCommand, Result>
{
    public async Task<Result> HandleAsync(RegisterDeviceCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var customer = await customers.GetWithDevicesAsync(command.CustomerId, cancellationToken);
        if (customer is null)
        {
            return IdentityErrors.NotFound;
        }

        var request = command.Request;
        var device = customer.RegisterDevice(tokenHasher.Hash(request.DeviceId), request.Platform.ToDomain(), request.FcmToken, timeProvider.GetUtcNow());
        if (device.FcmToken is not null)
        {
            await customers.ClearFcmTokenOfOtherCustomersAsync(device.FcmToken, customer.Id, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
