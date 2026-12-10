namespace Zebda.Application.Identity.Abstractions;

/// <summary>JWT audiences and claim names (docs/04 §4.8, docs/06 §2.1/§3.1).</summary>
public static class IdentityClaims
{
    public const string CustomerAudience = "zebda-customer";

    public const string AdminAudience = "zebda-admin";

    public const string ActorKind = "actor_kind";

    public const string CustomerActor = "customer";

    public const string AdminActor = "admin";

    public const string Subject = "sub";

    public const string SessionId = "sid";

    public const string Permission = "perm";
}
