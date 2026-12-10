using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity;

internal sealed class IdentityAccessGuard(ICustomerRepository customers, IAdminUserRepository admins) : IIdentityAccessGuard
{
    public async Task<AccessCheck> CheckCustomerAsync(Guid customerId, bool requireCompleteProfile, CancellationToken cancellationToken)
    {
        var access = await customers.GetAccessAsync(customerId, cancellationToken);
        return access switch
        {
            null => AccessCheck.Unauthorized,
            { Status: CustomerStatus.Blocked } => AccessCheck.CustomerBlocked,
            { Status: not CustomerStatus.Active } => AccessCheck.Unauthorized,
            { ProfileComplete: false } when requireCompleteProfile => AccessCheck.ProfileIncomplete,
            _ => AccessCheck.Allowed,
        };
    }

    public async Task<AccessCheck> CheckAdminAsync(Guid adminUserId, bool allowPendingPasswordChange, CancellationToken cancellationToken)
    {
        var access = await admins.GetAccessAsync(adminUserId, cancellationToken);
        return access switch
        {
            null or { IsActive: false } => AccessCheck.Unauthorized,
            { MustChangePassword: true } when !allowPendingPasswordChange => AccessCheck.PasswordChangeRequired,
            _ => AccessCheck.Allowed,
        };
    }
}
