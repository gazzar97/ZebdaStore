namespace Zebda.Application.Identity.Contracts;

/// <summary>Public admin identity used by other modules (e.g. audit log names).</summary>
public sealed record AdminUserSummary(Guid Id, string Email, string FullName);

public interface IAdminUserDirectory
{
    /// <summary>Admins that exist among <paramref name="ids"/>, keyed by id.</summary>
    Task<IReadOnlyDictionary<Guid, AdminUserSummary>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
