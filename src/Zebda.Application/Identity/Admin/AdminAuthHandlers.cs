using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Admin;

/// <summary>
/// <c>POST /admin/auth/login</c>: lockout is checked before the password; an unknown e-mail still runs a hash
/// verification; unknown e-mail, wrong password and inactive admin give the same error (docs/06 §3.1).
/// </summary>
internal sealed partial class AdminLoginHandler(
    IUnitOfWork unitOfWork,
    IAdminUserRepository admins,
    IAdminRoleRepository roles,
    IAdminRefreshTokenRepository refreshTokens,
    IPasswordHasher passwordHasher,
    ITokenHasher tokenHasher,
    IRefreshTokenGenerator refreshTokenGenerator,
    IAccessTokenIssuer accessTokenIssuer,
    IOptions<AdminLockoutOptions> lockoutOptions,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider,
    ILogger<AdminLoginHandler> logger) : ICommandHandler<AdminLoginRequest, Result<AdminAuthResponse>>
{
    private readonly Lazy<string> _dummyHash = new(() => passwordHasher.Hash("zebda-dummy-password-for-timing"));

    public async Task<Result<AdminAuthResponse>> HandleAsync(AdminLoginRequest command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var admin = await admins.GetByEmailAsync(AdminUser.NormalizeEmail(command.Email), forUpdate: true, cancellationToken);
        if (admin is null)
        {
            passwordHasher.Verify(_dummyHash.Value, command.Password);
            return IdentityErrors.AdminInvalidCredentials;
        }

        var now = timeProvider.GetUtcNow();
        if (admin.IsLockedOut(now))
        {
            return IdentityErrors.AdminLockedOut(admin.RemainingLockout(now));
        }

        var check = passwordHasher.Verify(admin.PasswordHash, command.Password);
        if (check == PasswordCheck.Failed)
        {
            if (!admin.IsActive)
            {
                return IdentityErrors.AdminInvalidCredentials;
            }

            var lockout = lockoutOptions.Value;
            var lockedNow = admin.RecordFailedLogin(now, lockout.MaxFailures, TimeSpan.FromMinutes(lockout.Minutes));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            if (lockedNow)
            {
                LogLockedOut(logger, admin.Id);
                return IdentityErrors.AdminLockedOut(admin.RemainingLockout(now));
            }

            return IdentityErrors.AdminInvalidCredentials;
        }

        if (!admin.IsActive)
        {
            return IdentityErrors.AdminInvalidCredentials;
        }

        if (check == PasswordCheck.SuccessRehashNeeded)
        {
            admin.SetPassword(passwordHasher.Hash(command.Password), admin.MustChangePassword, now);
        }

        admin.RecordSuccessfulLogin(now);
        var settings = jwtOptions.Value;
        var refreshToken = refreshTokenGenerator.Generate();
        var stored = AdminRefreshToken.StartSession(
            admin.Id,
            tokenHasher.Hash(refreshToken),
            now,
            TimeSpan.FromMinutes(settings.AdminRefreshIdleMinutes),
            TimeSpan.FromHours(settings.AdminSessionHours));
        refreshTokens.Add(stored);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var profile = await AdminProfileBuilder.BuildProfileAsync(admin, roles, admins, cancellationToken);
        var access = accessTokenIssuer.IssueAdmin(admin.Id, stored.FamilyId, profile.Permissions);
        LogLoggedIn(logger, admin.Id);
        return new AdminAuthResponse(access.Token, access.ExpiresAt.UtcDateTime, refreshToken, stored.ExpiresAt.UtcDateTime, profile);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Admin {AdminUserId} locked out after repeated failed logins")]
    private static partial void LogLockedOut(ILogger logger, Guid adminUserId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin {AdminUserId} logged in")]
    private static partial void LogLoggedIn(ILogger logger, Guid adminUserId);
}

/// <summary><c>POST /admin/auth/refresh</c>: rotation with reuse detection, idle and absolute limits, fresh permissions.</summary>
internal sealed class AdminRefreshHandler(
    IUnitOfWork unitOfWork,
    IAdminUserRepository admins,
    IAdminRoleRepository roles,
    IAdminRefreshTokenRepository refreshTokens,
    ITokenHasher tokenHasher,
    IRefreshTokenGenerator refreshTokenGenerator,
    IAccessTokenIssuer accessTokenIssuer,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider) : ICommandHandler<AdminRefreshRequest, Result<AdminAuthResponse>>
{
    public async Task<Result<AdminAuthResponse>> HandleAsync(AdminRefreshRequest command, CancellationToken cancellationToken)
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
            await refreshTokens.RevokeFamilyAsync(token.AdminUserId, token.FamilyId, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return IdentityErrors.RefreshInvalid;
        }

        if (!token.IsActive(now))
        {
            return IdentityErrors.RefreshInvalid;
        }

        var admin = await admins.GetByIdAsync(token.AdminUserId, forUpdate: false, cancellationToken);
        if (admin is null || !admin.IsActive)
        {
            await refreshTokens.RevokeFamilyAsync(token.AdminUserId, token.FamilyId, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return IdentityErrors.RefreshInvalid;
        }

        var refreshToken = refreshTokenGenerator.Generate();
        var next = token.Rotate(tokenHasher.Hash(refreshToken), now, TimeSpan.FromMinutes(jwtOptions.Value.AdminRefreshIdleMinutes));
        refreshTokens.Add(next);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var profile = await AdminProfileBuilder.BuildProfileAsync(admin, roles, admins, cancellationToken);
        var access = accessTokenIssuer.IssueAdmin(admin.Id, token.FamilyId, profile.Permissions);
        return new AdminAuthResponse(access.Token, access.ExpiresAt.UtcDateTime, refreshToken, next.ExpiresAt.UtcDateTime, profile);
    }
}

internal sealed class AdminLogoutHandler(IAdminRefreshTokenRepository refreshTokens, TimeProvider timeProvider)
    : ICommandHandler<AdminLogoutCommand, Result>
{
    public async Task<Result> HandleAsync(AdminLogoutCommand command, CancellationToken cancellationToken)
    {
        await refreshTokens.RevokeFamilyAsync(command.AdminUserId, command.SessionId, timeProvider.GetUtcNow(), cancellationToken);
        return Result.Success();
    }
}

internal sealed class GetAdminMeHandler(IAdminUserRepository admins, IAdminRoleRepository roles)
    : IQueryHandler<GetAdminMeQuery, Result<AdminProfile>>
{
    public async Task<Result<AdminProfile>> HandleAsync(GetAdminMeQuery query, CancellationToken cancellationToken)
    {
        var admin = await admins.GetByIdAsync(query.AdminUserId, forUpdate: false, cancellationToken);
        if (admin is null)
        {
            return IdentityErrors.NotFound;
        }

        return await AdminProfileBuilder.BuildProfileAsync(admin, roles, admins, cancellationToken);
    }
}

/// <summary><c>PUT /admin/me/password</c>: clears the forced change and revokes the admin's other sessions.</summary>
internal sealed class ChangeAdminPasswordHandler(
    IUnitOfWork unitOfWork,
    IAdminUserRepository admins,
    IAdminRefreshTokenRepository refreshTokens,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : ICommandHandler<ChangeAdminPasswordCommand, Result>
{
    public const string SamePasswordMessage = "كلمة المرور الجديدة يجب أن تختلف عن الحالية";

    public async Task<Result> HandleAsync(ChangeAdminPasswordCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var admin = await admins.GetByIdAsync(command.AdminUserId, forUpdate: true, cancellationToken);
        if (admin is null)
        {
            return IdentityErrors.NotFound;
        }

        if (passwordHasher.Verify(admin.PasswordHash, command.Request.CurrentPassword) == PasswordCheck.Failed)
        {
            return IdentityErrors.AdminCurrentPasswordInvalid;
        }

        if (string.Equals(command.Request.CurrentPassword, command.Request.NewPassword, StringComparison.Ordinal))
        {
            return IdentityErrors.Field("newPassword", SamePasswordMessage);
        }

        var now = timeProvider.GetUtcNow();
        admin.SetPassword(passwordHasher.Hash(command.Request.NewPassword), mustChangePassword: false, now);
        await refreshTokens.RevokeAllAsync(admin.Id, exceptFamilyId: command.SessionId, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
