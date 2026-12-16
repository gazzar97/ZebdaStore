namespace Zebda.Application.Abstractions;

/// <summary>Who is performing the current operation.</summary>
public enum ActorKind
{
    Anonymous,
    Customer,
    Admin,
    System,
}

/// <summary>The caller of the current request or background operation.</summary>
public interface ICurrentActor
{
    ActorKind Kind { get; }

    /// <summary>Customer or admin user id; <c>null</c> for anonymous and system actors.</summary>
    Guid? Id { get; }

    string? Ip { get; }

    string? UserAgent { get; }

    /// <summary>Whether the caller (an admin) holds <paramref name="permission"/> (token <c>perm</c> claims); always <c>false</c> for others.</summary>
    bool HasPermission(string permission);
}
