using Zebda.Application.Abstractions;
using Zebda.Application.Common;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Admin;

internal sealed class GetAdminUserHandler(IAdminUserRepository admins, IAdminRoleRepository roles, TimeProvider timeProvider)
    : IQueryHandler<GetAdminUserQuery, Result<Versioned<AdminUserResponse>>>
{
    public async Task<Result<Versioned<AdminUserResponse>>> HandleAsync(GetAdminUserQuery query, CancellationToken cancellationToken)
    {
        var admin = await admins.GetByIdAsync(query.Id, forUpdate: false, cancellationToken);
        if (admin is null)
        {
            return IdentityErrors.NotFound;
        }

        var roleRows = await roles.GetByIdsAsync(admin.Roles.Select(r => r.RoleId).ToArray(), cancellationToken);
        return new Versioned<AdminUserResponse>(
            AdminProfileBuilder.ToResponse(admin, roleRows, timeProvider.GetUtcNow()),
            admins.GetVersion(admin));
    }
}

/// <summary><c>POST /admin/admin-users</c>: one-time temporary password, forced change at first login (D-034).</summary>
internal sealed class CreateAdminUserHandler(
    IUnitOfWork unitOfWork,
    IAdminUserRepository admins,
    IAdminRoleRepository roles,
    IPasswordHasher passwordHasher,
    ITemporaryPasswordGenerator passwordGenerator,
    TimeProvider timeProvider) : ICommandHandler<CreateAdminUserRequest, Result<Versioned<CreateAdminUserResponse>>>
{
    public async Task<Result<Versioned<CreateAdminUserResponse>>> HandleAsync(CreateAdminUserRequest command, CancellationToken cancellationToken)
    {
        var email = AdminUser.NormalizeEmail(command.Email);
        if (await admins.EmailExistsAsync(email, cancellationToken))
        {
            return IdentityErrors.AdminEmailTaken;
        }

        var roleIds = command.RoleIds.Distinct().ToArray();
        var roleRows = await roles.GetByIdsAsync(roleIds, cancellationToken);
        if (roleRows.Count != roleIds.Length)
        {
            return AdminUserRules.UnknownRole();
        }

        var now = timeProvider.GetUtcNow();
        var temporaryPassword = passwordGenerator.Generate();
        var admin = AdminUser.Create(email, command.FullName, passwordHasher.Hash(temporaryPassword), mustChangePassword: true, now);
        admin.AssignRoles(roleIds, now);
        admins.Add(admin);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique && ex.ConstraintName == IdentityConstraints.AdminUserEmail)
        {
            // A concurrent create with the same e-mail won after the pre-check.
            return IdentityErrors.AdminEmailTaken;
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.ForeignKey && ex.ConstraintName == IdentityConstraints.AdminUserRoleRole)
        {
            // A selected role was deleted concurrently.
            return AdminUserRules.UnknownRole();
        }

        return new Versioned<CreateAdminUserResponse>(
            new CreateAdminUserResponse(AdminProfileBuilder.ToResponse(admin, roleRows, now), temporaryPassword),
            admins.GetVersion(admin));
    }
}

/// <summary><c>PUT /admin/admin-users/{id}</c> with <c>If-Match</c>; never leaves the system without an active <c>admins.manage</c> holder.</summary>
internal sealed class UpdateAdminUserHandler(
    IUnitOfWork unitOfWork,
    IAdminManagersLock managersLock,
    IAdminUserRepository admins,
    IAdminRoleRepository roles,
    IAdminRefreshTokenRepository refreshTokens,
    TimeProvider timeProvider) : ICommandHandler<UpdateAdminUserCommand, Result<Versioned<AdminUserResponse>>>
{
    public async Task<Result<Versioned<AdminUserResponse>>> HandleAsync(UpdateAdminUserCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await managersLock.LockAsync(cancellationToken);
        var admin = await admins.GetByIdAsync(command.Id, forUpdate: false, cancellationToken);
        if (admin is null)
        {
            return IdentityErrors.NotFound;
        }

        var request = command.Request;
        var roleIds = request.RoleIds.Distinct().ToArray();
        var roleRows = await roles.GetByIdsAsync(roleIds, cancellationToken);
        if (roleRows.Count != roleIds.Length)
        {
            return AdminUserRules.UnknownRole();
        }

        admins.SetExpectedVersion(admin, command.ExpectedVersion);
        var now = timeProvider.GetUtcNow();
        var wasActive = admin.IsActive;
        admin.Rename(request.FullName, now);
        admin.AssignRoles(roleIds, now);
        if (request.IsActive)
        {
            admin.Activate(now);
        }
        else
        {
            admin.Deactivate(now);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return IdentityErrors.PreconditionFailed;
        }

        if (await admins.CountActiveManagersAsync(cancellationToken) == 0)
        {
            return IdentityErrors.LastAdminManager;
        }

        if (wasActive && !admin.IsActive)
        {
            await refreshTokens.RevokeAllAsync(admin.Id, exceptFamilyId: null, now, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new Versioned<AdminUserResponse>(AdminProfileBuilder.ToResponse(admin, roleRows, now), admins.GetVersion(admin));
    }
}

/// <summary><c>DELETE /admin/admin-users/{id}</c>: soft deactivation (idempotent) that revokes the user's sessions.</summary>
internal sealed class DeactivateAdminUserHandler(
    IUnitOfWork unitOfWork,
    IAdminManagersLock managersLock,
    IAdminUserRepository admins,
    IAdminRefreshTokenRepository refreshTokens,
    TimeProvider timeProvider) : ICommandHandler<DeactivateAdminUserCommand, Result>
{
    public async Task<Result> HandleAsync(DeactivateAdminUserCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await managersLock.LockAsync(cancellationToken);
        var admin = await admins.GetByIdAsync(command.Id, forUpdate: true, cancellationToken);
        if (admin is null)
        {
            return IdentityErrors.NotFound;
        }

        if (!admin.IsActive)
        {
            return Result.Success();
        }

        var now = timeProvider.GetUtcNow();
        admin.Deactivate(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (await admins.CountActiveManagersAsync(cancellationToken) == 0)
        {
            return IdentityErrors.LastAdminManager;
        }

        await refreshTokens.RevokeAllAsync(admin.Id, exceptFamilyId: null, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary><c>POST /admin/admin-users/{id}/reset-password</c>: new temporary password, lockout cleared, sessions revoked.</summary>
internal sealed class ResetAdminUserPasswordHandler(
    IUnitOfWork unitOfWork,
    IAdminUserRepository admins,
    IAdminRefreshTokenRepository refreshTokens,
    IPasswordHasher passwordHasher,
    ITemporaryPasswordGenerator passwordGenerator,
    TimeProvider timeProvider) : ICommandHandler<ResetAdminUserPasswordCommand, Result<TemporaryPasswordResponse>>
{
    public async Task<Result<TemporaryPasswordResponse>> HandleAsync(ResetAdminUserPasswordCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var admin = await admins.GetByIdAsync(command.Id, forUpdate: true, cancellationToken);
        if (admin is null)
        {
            return IdentityErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var temporaryPassword = passwordGenerator.Generate();
        admin.ResetPassword(passwordHasher.Hash(temporaryPassword), now);
        await refreshTokens.RevokeAllAsync(admin.Id, exceptFamilyId: null, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new TemporaryPasswordResponse(temporaryPassword);
    }
}

internal static class AdminUserRules
{
    public static Error UnknownRole() => IdentityErrors.Field("roleIds", "دور غير موجود");
}
