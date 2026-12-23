using Microsoft.AspNetCore.Mvc;
using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common;
using Zebda.Application.Common.Paging;
using Zebda.Application.Gamification.Admin;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Gamification;

/// <summary>
/// Admin campaigns (docs/06 §3.5). The bodies have no FluentValidation filter: the handlers check them on one path, with
/// the database and in the documented order.
/// </summary>
public static class AdminCampaignEndpoints
{
    public const string Tag = "AdminCampaigns";

    public static IEndpointRouteBuilder MapAdminCampaignEndpoints(this IEndpointRouteBuilder api)
    {
        var campaigns = api.MapGroup("/admin/campaigns").WithTags(Tag);

        campaigns.MapGet("/", async ([AsParameters] CampaignListQueryParameters parameters, HttpContext http, IQueryHandler<AdminListCampaignsQuery, PagedResponse<AdminCampaignListItem>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery();
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("AdminListCampaigns")
            .WithSummary("قائمة الحملات")
            .RequireAdmin(Permissions.MarketingRead)
            .Produces<PagedResponse<AdminCampaignListItem>>()
            .ProducesValidationProblem()
            .ProducesAdminProblems();

        campaigns.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<AdminGetCampaignQuery, Result<Versioned<AdminCampaignResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminGetCampaignQuery(id), cancellationToken)).ToVersionedResult(http))
            .WithName("AdminGetCampaign")
            .WithETag()
            .WithSummary("بيانات حملة")
            .RequireAdmin(Permissions.MarketingRead)
            .Produces<AdminCampaignResponse>()
            .ProducesAdminNotFound();

        campaigns.MapPost("/", async (CampaignRequest request, HttpContext http, ICommandHandler<CampaignRequest, Result<Versioned<AdminCampaignResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToCreatedResult(http, c => $"/api/v1/admin/campaigns/{c.Id}"))
            .WithName("AdminCreateCampaign")
            .WithETag()
            .WithSummary("إضافة حملة (مسودة)")
            .RequireAdmin(Permissions.MarketingWrite)
            .Produces<AdminCampaignResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesAdminProblems();

        campaigns.MapPut("/{id:guid}", async (Guid id, CampaignRequest request, HttpContext http, ICommandHandler<UpdateCampaignCommand, Result<Versioned<AdminCampaignResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new UpdateCampaignCommand(id, version, request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName("AdminUpdateCampaign")
            .WithIfMatch()
            .WithSummary("تعديل حملة")
            .RequireAdmin(Permissions.MarketingWrite)
            .Produces<AdminCampaignResponse>()
            .ProducesValidationProblem()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesPreconditionProblems();

        campaigns.MapPost("/validate", async (CampaignRequest request, IQueryHandler<ValidateCampaignQuery, CampaignValidationResponse> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new ValidateCampaignQuery(request), cancellationToken)))
            .WithName("AdminValidateCampaign")
            .WithSummary("فحص بيانات حملة بدون حفظ")
            .RequireAdmin(Permissions.MarketingWrite)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesAdminProblems();

        MapLifecycle(campaigns);
        return api;
    }

    /// <summary><c>POST {id}/activate|pause|resume|end</c> → 204 (no <c>If-Match</c>).</summary>
    private static void MapLifecycle(RouteGroupBuilder campaigns)
    {
        (CampaignAction Action, string Route, string Summary)[] actions =
        [
            (CampaignAction.Activate, "activate", "تفعيل الحملة أو جدولتها"),
            (CampaignAction.Pause, "pause", "إيقاف الحملة مؤقتاً"),
            (CampaignAction.Resume, "resume", "استئناف الحملة"),
            (CampaignAction.End, "end", "إنهاء الحملة"),
        ];

        foreach (var (action, route, summary) in actions)
        {
            campaigns.MapPost($"/{{id:guid}}/{route}", async (Guid id, ICommandHandler<SetCampaignStatusCommand, Result> handler, CancellationToken cancellationToken) =>
                    (await handler.HandleAsync(new SetCampaignStatusCommand(id, action), cancellationToken)).ToHttpResult())
                .WithName($"Admin{action}Campaign")
                .WithSummary(summary)
                .RequireAdmin(Permissions.MarketingPublish)
                .Produces(StatusCodes.Status204NoContent)
                .ProducesAdminNotFound()
                .ProducesProblem(StatusCodes.Status409Conflict);
        }
    }
}

/// <summary>Query string of <c>GET /admin/campaigns</c> (docs/06 §3.5).</summary>
public sealed class CampaignListQueryParameters
{
    [FromQuery(Name = "q")]
    public string? Q { get; init; }

    /// <summary>A <c>CampaignStatus</c> name (case-insensitive); documented as that enum.</summary>
    [FromQuery(Name = "status")]
    public string? Status { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public AdminListCampaignsQuery ToQuery() => new(Q, Status, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}
