using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Common;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Catalog;

/// <summary>Shared conventions of the admin catalogue endpoints.</summary>
internal static class AdminCatalogEndpointExtensions
{
    public const string Tag = "AdminCatalog";

    /// <summary>401/403 plus 404.</summary>
    public static RouteHandlerBuilder ProducesAdminNotFound(this RouteHandlerBuilder builder) =>
        builder.ProducesAdminProblems().ProducesProblem(StatusCodes.Status404NotFound);

    /// <summary>The <c>If-Match</c> family: 412 and 428.</summary>
    public static RouteHandlerBuilder ProducesPreconditionProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);

    /// <summary>201 with <c>Location</c> and <c>ETag</c>.</summary>
    public static IResult ToCreatedResult<T>(this Result<Versioned<T>> result, HttpContext http, Func<T, string> location) =>
        result.ToHttpResult(created =>
        {
            http.Response.SetETag(created.Version);
            return TypedResults.Created(location(created.Value), created.Value);
        });
}
