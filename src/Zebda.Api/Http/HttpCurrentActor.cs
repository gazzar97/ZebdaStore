using System.Security.Claims;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;

namespace Zebda.Api.Http;

/// <summary>
/// <see cref="ICurrentActor"/> from the current HTTP request. Outside a request (background work) the actor is
/// <see cref="ActorKind.System"/>. Token claims are defined in P1 (auth); until then requests are anonymous.
/// </summary>
internal sealed class HttpCurrentActor(IHttpContextAccessor accessor) : ICurrentActor
{
    public const string ActorKindClaim = "actor_kind";

    public ActorKind Kind
    {
        get
        {
            var context = accessor.HttpContext;
            if (context is null)
            {
                return ActorKind.System;
            }

            if (context.User.Identity?.IsAuthenticated != true)
            {
                return ActorKind.Anonymous;
            }

            return string.Equals(context.User.FindFirstValue(ActorKindClaim), "admin", StringComparison.OrdinalIgnoreCase)
                ? ActorKind.Admin
                : ActorKind.Customer;
        }
    }

    public Guid? Id
    {
        get
        {
            var user = accessor.HttpContext?.User;
            var value = user?.FindFirstValue("sub") ?? user?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public bool HasPermission(string permission) =>
        Kind == ActorKind.Admin && accessor.HttpContext?.User.HasClaim(IdentityClaims.Permission, permission) == true;

    public string? Ip => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent
    {
        get
        {
            var value = accessor.HttpContext?.Request.Headers.UserAgent.ToString();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
