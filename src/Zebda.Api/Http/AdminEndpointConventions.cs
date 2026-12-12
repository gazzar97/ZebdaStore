using Zebda.Api.Http.Auth;
using Zebda.Application.Common;
using Zebda.Domain.Common;

namespace Zebda.Api.Http;

/// <summary>Conventions shared by every module's admin endpoints.</summary>
public static class AdminEndpointConventions
{
    /// <summary>Documents 401 and 403.</summary>
    public static RouteHandlerBuilder ProducesAdminProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);

    /// <summary>200 with the value and its <c>ETag</c>.</summary>
    public static IResult ToVersionedResult<T>(this Result<Versioned<T>> result, HttpContext http) =>
        result.ToHttpResult(versioned =>
        {
            http.Response.SetETag(versioned.Version);
            return TypedResults.Ok(versioned.Value);
        });
}
