using Zebda.Application.Abstractions;
using Zebda.Application.Common;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Admin;

internal sealed class GetRoleHandler(IAdminRoleRepository roles) : IQueryHandler<GetRoleQuery, Result<Versioned<RoleResponse>>>
{
    public async Task<Result<Versioned<RoleResponse>>> HandleAsync(GetRoleQuery query, CancellationToken cancellationToken)
    {
        var role = await roles.GetByIdAsync(query.Id, cancellationToken);
        if (role is null)
        {
            return IdentityErrors.NotFound;
        }

        var users = await roles.CountUsersAsync(role.Id, cancellationToken);
        return new Versioned<RoleResponse>(AdminProfileBuilder.ToResponse(role, users), roles.GetVersion(role));
    }
}

internal sealed class ListRolesHandler(IAdminRoleRepository roles) : IQueryHandler<ListRolesQuery, IReadOnlyList<RoleResponse>>
{
    public async Task<IReadOnlyList<RoleResponse>> HandleAsync(ListRolesQuery query, CancellationToken cancellationToken)
    {
        var all = await roles.GetAllAsync(cancellationToken);
        var items = new List<RoleResponse>(all.Count);
        foreach (var role in all.OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name, StringComparer.Ordinal))
        {
            items.Add(AdminProfileBuilder.ToResponse(role, await roles.CountUsersAsync(role.Id, cancellationToken)));
        }

        return items;
    }
}

internal sealed class CreateRoleHandler(IUnitOfWork unitOfWork, IAdminRoleRepository roles, TimeProvider timeProvider)
    : ICommandHandler<RoleRequest, Result<Versioned<RoleResponse>>>
{
    public async Task<Result<Versioned<RoleResponse>>> HandleAsync(RoleRequest command, CancellationToken cancellationToken)
    {
        var unknown = RoleRules.FindUnknownPermission(command.Permissions);
        if (unknown is not null)
        {
            return unknown;
        }

        if (await roles.NameExistsAsync(command.Name.Trim(), exceptRoleId: null, cancellationToken))
        {
            return IdentityErrors.RoleNameTaken;
        }

        var role = AdminRole.Create(command.Name, command.Description, command.Permissions, isSystem: false, timeProvider.GetUtcNow());
        roles.Add(role);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique && ex.ConstraintName == IdentityConstraints.AdminRoleNameLower)
        {
            // A concurrent create with the same name won after the pre-check.
            return IdentityErrors.RoleNameTaken;
        }

        return new Versioned<RoleResponse>(AdminProfileBuilder.ToResponse(role, 0), roles.GetVersion(role));
    }
}

/// <summary><c>PUT /admin/roles/{id}</c> with <c>If-Match</c>; system names and <c>SuperAdmin</c> permissions are locked.</summary>
internal sealed class UpdateRoleHandler(
    IUnitOfWork unitOfWork,
    IAdminManagersLock managersLock,
    IAdminRoleRepository roles,
    IAdminUserRepository admins,
    TimeProvider timeProvider) : ICommandHandler<UpdateRoleCommand, Result<Versioned<RoleResponse>>>
{
    public async Task<Result<Versioned<RoleResponse>>> HandleAsync(UpdateRoleCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var unknown = RoleRules.FindUnknownPermission(request.Permissions);
        if (unknown is not null)
        {
            return unknown;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await managersLock.LockAsync(cancellationToken);
        var role = await roles.GetByIdAsync(command.Id, cancellationToken);
        if (role is null)
        {
            return IdentityErrors.NotFound;
        }

        roles.SetExpectedVersion(role, command.ExpectedVersion);
        var now = timeProvider.GetUtcNow();
        var updated = role.Update(request.Name, request.Description, request.Permissions, now);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        if (await roles.NameExistsAsync(role.Name, exceptRoleId: role.Id, cancellationToken))
        {
            return IdentityErrors.RoleNameTaken;
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return IdentityErrors.PreconditionFailed;
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique && ex.ConstraintName == IdentityConstraints.AdminRoleNameLower)
        {
            return IdentityErrors.RoleNameTaken;
        }

        if (await admins.CountActiveManagersAsync(cancellationToken) == 0)
        {
            return IdentityErrors.LastAdminManager;
        }

        await transaction.CommitAsync(cancellationToken);
        var users = await roles.CountUsersAsync(role.Id, cancellationToken);
        return new Versioned<RoleResponse>(AdminProfileBuilder.ToResponse(role, users), roles.GetVersion(role));
    }
}

internal sealed class DeleteRoleHandler(IUnitOfWork unitOfWork, IAdminManagersLock managersLock, IAdminRoleRepository roles)
    : ICommandHandler<DeleteRoleCommand, Result>
{
    public async Task<Result> HandleAsync(DeleteRoleCommand command, CancellationToken cancellationToken)
    {
        // Same lock as role/user updates, so the "no users" check and the delete see a stable assignment set.
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await managersLock.LockAsync(cancellationToken);
        var role = await roles.GetByIdAsync(command.Id, cancellationToken);
        if (role is null)
        {
            return IdentityErrors.NotFound;
        }

        var deletable = role.EnsureDeletable();
        if (deletable.IsFailure)
        {
            return deletable;
        }

        if (await roles.CountUsersAsync(role.Id, cancellationToken) > 0)
        {
            return IdentityErrors.RoleInUse;
        }

        roles.Remove(role);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.ForeignKey && ex.ConstraintName == IdentityConstraints.AdminUserRoleRole)
        {
            // A user was given this role by a request that does not take the managers lock (e.g. user create).
            return IdentityErrors.RoleInUse;
        }

        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

internal sealed class ListPermissionsHandler : IQueryHandler<ListPermissionsQuery, IReadOnlyList<PermissionResponse>>
{
    public Task<IReadOnlyList<PermissionResponse>> HandleAsync(ListPermissionsQuery query, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PermissionResponse>>(
            Permissions.Catalogue.Select(p => new PermissionResponse(p.Key, p.Group, p.Description)).ToArray());
}

internal static class RoleRules
{
    public static Error? FindUnknownPermission(IEnumerable<string> permissions) =>
        permissions.Any(p => !Permissions.IsKnown(p)) ? IdentityErrors.Field("permissions", "صلاحية غير معروفة") : null;
}
