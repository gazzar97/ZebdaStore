using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Platform.AuditLogs;

namespace Zebda.Api.Endpoints.Platform;

/// <summary><c>GET /admin/audit-logs</c> (docs/06 §3.6, A15); requires <c>audit.read</c>.</summary>
public static class AuditLogEndpoints
{
    public static IEndpointRouteBuilder MapAuditLogEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/admin/audit-logs", async ([AsParameters] AuditLogsQueryParameters parameters, HttpContext http, IQueryHandler<ListAuditLogsQuery, PagedResponse<AuditLogEntryResponse>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery();
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithTags("AdminAudit")
            .WithName("ListAuditLogs")
            .WithSummary("سجل العمليات")
            .RequireAdmin(Permissions.AuditRead)
            .Produces<PagedResponse<AuditLogEntryResponse>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return api;
    }
}
