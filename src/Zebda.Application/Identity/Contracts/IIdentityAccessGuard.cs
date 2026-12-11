namespace Zebda.Application.Identity.Contracts;

/// <summary>Outcome of the per-request account check (docs/04 §4.8 Authorisation).</summary>
public enum AccessCheck
{
    Allowed,

    /// <summary>Missing, deleted, pending deletion or inactive → <c>401 common.unauthorized</c>.</summary>
    Unauthorized,

    /// <summary><c>403 customer.blocked</c>.</summary>
    CustomerBlocked,

    /// <summary><c>403 profile.incomplete</c>.</summary>
    ProfileIncomplete,

    /// <summary><c>403 admin.password_change_required</c>.</summary>
    PasswordChangeRequired,
}

/// <summary>Re-checks the caller's account on every request (used by the API's endpoint filters of every module).</summary>
public interface IIdentityAccessGuard
{
    Task<AccessCheck> CheckCustomerAsync(Guid customerId, bool requireCompleteProfile, CancellationToken cancellationToken);

    Task<AccessCheck> CheckAdminAsync(Guid adminUserId, bool allowPendingPasswordChange, CancellationToken cancellationToken);
}
