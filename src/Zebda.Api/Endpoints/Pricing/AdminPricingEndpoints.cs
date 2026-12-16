using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Pricing.Admin;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Pricing;

/// <summary>Admin promotions and promo codes (docs/06 §3.5, A10/A11).</summary>
public static class AdminPricingEndpoints
{
    public const string Tag = "AdminPricing";

    public static IEndpointRouteBuilder MapAdminPricingEndpoints(this IEndpointRouteBuilder api)
    {
        MapPromotions(api.MapGroup("/admin/promotions").WithTags(Tag));
        MapPromoCodes(api.MapGroup("/admin/promo-codes").WithTags(Tag));
        return api;
    }

    private static void MapPromotions(RouteGroupBuilder promotions)
    {
        promotions.MapGet("/", async ([AsParameters] MarketingListQueryParameters parameters, HttpContext http, IQueryHandler<AdminListPromotionsQuery, PagedResponse<PromotionResponse>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToPromotionsQuery();
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("AdminListPromotions")
            .WithSummary("قائمة العروض")
            .RequireAdmin(Permissions.MarketingRead)
            .Produces<PagedResponse<PromotionResponse>>()
            .ProducesValidationProblem()
            .ProducesAdminProblems();

        promotions.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<AdminGetPromotionQuery, Result<Versioned<PromotionResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminGetPromotionQuery(id), cancellationToken)).ToVersionedResult(http))
            .WithName("AdminGetPromotion")
            .WithETag()
            .WithSummary("بيانات عرض")
            .RequireAdmin(Permissions.MarketingRead)
            .Produces<PromotionResponse>()
            .ProducesAdminNotFound();

        promotions.MapPost("/", async (PromotionRequest request, HttpContext http, ICommandHandler<PromotionRequest, Result<Versioned<PromotionResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToCreatedResult(http, p => $"/api/v1/admin/promotions/{p.Id}"))
            .WithName("AdminCreatePromotion")
            .WithETag()
            .WithSummary("إضافة عرض (مسودة)")
            .RequireAdmin(Permissions.MarketingWrite)
            .WithValidation<PromotionRequest>()
            .Produces<PromotionResponse>(StatusCodes.Status201Created)
            .ProducesAdminProblems();

        promotions.MapPut("/{id:guid}", async (Guid id, PromotionRequest request, HttpContext http, ICommandHandler<UpdatePromotionCommand, Result<Versioned<PromotionResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new UpdatePromotionCommand(id, version, request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName("AdminUpdatePromotion")
            .WithIfMatch()
            .WithSummary("تعديل عرض")
            .RequireAdmin(Permissions.MarketingWrite)
            .WithValidation<PromotionRequest>()
            .Produces<PromotionResponse>()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesPreconditionProblems();

        MapLifecycle(promotions, "Promotion", "العرض", (id, action) => new SetPromotionStatusCommand(id, action));
    }

    private static void MapPromoCodes(RouteGroupBuilder codes)
    {
        codes.MapGet("/", async ([AsParameters] MarketingListQueryParameters parameters, HttpContext http, IQueryHandler<AdminListPromoCodesQuery, PagedResponse<PromoCodeResponse>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToPromoCodesQuery();
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("AdminListPromoCodes")
            .WithSummary("قائمة أكواد الخصم")
            .RequireAdmin(Permissions.MarketingRead)
            .Produces<PagedResponse<PromoCodeResponse>>()
            .ProducesValidationProblem()
            .ProducesAdminProblems();

        codes.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<AdminGetPromoCodeQuery, Result<Versioned<PromoCodeResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminGetPromoCodeQuery(id), cancellationToken)).ToVersionedResult(http))
            .WithName("AdminGetPromoCode")
            .WithETag()
            .WithSummary("بيانات كود خصم")
            .RequireAdmin(Permissions.MarketingRead)
            .Produces<PromoCodeResponse>()
            .ProducesAdminNotFound();

        codes.MapPost("/", async (PromoCodeRequest request, HttpContext http, ICommandHandler<PromoCodeRequest, Result<Versioned<PromoCodeResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToCreatedResult(http, c => $"/api/v1/admin/promo-codes/{c.Id}"))
            .WithName("AdminCreatePromoCode")
            .WithETag()
            .WithSummary("إضافة كود خصم (مسودة)")
            .RequireAdmin(Permissions.MarketingWrite)
            .WithValidation<PromoCodeRequest>()
            .Produces<PromoCodeResponse>(StatusCodes.Status201Created)
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status409Conflict);

        codes.MapPut("/{id:guid}", async (Guid id, PromoCodeRequest request, HttpContext http, ICommandHandler<UpdatePromoCodeCommand, Result<Versioned<PromoCodeResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new UpdatePromoCodeCommand(id, version, request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName("AdminUpdatePromoCode")
            .WithIfMatch()
            .WithSummary("تعديل كود خصم")
            .RequireAdmin(Permissions.MarketingWrite)
            .WithValidation<PromoCodeRequest>()
            .Produces<PromoCodeResponse>()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesPreconditionProblems();

        MapLifecycle(codes, "PromoCode", "كود الخصم", (id, action) => new SetPromoCodeStatusCommand(id, action));

        codes.MapGet("/{id:guid}/redemptions", async (Guid id, [AsParameters] RedemptionsQueryParameters parameters, HttpContext http, IQueryHandler<AdminListPromoCodeRedemptionsQuery, Result<PagedResponse<PromoCodeRedemptionResponse>>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery(id);
                return await http.ValidateAsync(query) ?? (await handler.HandleAsync(query, cancellationToken)).ToHttpResult();
            })
            .WithName("AdminListPromoCodeRedemptions")
            .WithSummary("استخدامات كود الخصم")
            .RequireAdmin(Permissions.MarketingRead)
            .Produces<PagedResponse<PromoCodeRedemptionResponse>>()
            .ProducesValidationProblem()
            .ProducesAdminNotFound();
    }

    /// <summary><c>POST {id}/activate|pause|end</c> → 204 (no <c>If-Match</c>, as catalogue activation).</summary>
    private static void MapLifecycle<TCommand>(RouteGroupBuilder group, string resource, string label, Func<Guid, MarketingAction, TCommand> command)
    {
        (MarketingAction Action, string Route, string Summary)[] actions =
        [
            (MarketingAction.Activate, "activate", $"تفعيل {label}"),
            (MarketingAction.Pause, "pause", $"إيقاف {label} مؤقتاً"),
            (MarketingAction.End, "end", $"إنهاء {label}"),
        ];

        foreach (var (action, route, summary) in actions)
        {
            group.MapPost($"/{{id:guid}}/{route}", async (Guid id, ICommandHandler<TCommand, Result> handler, CancellationToken cancellationToken) =>
                    (await handler.HandleAsync(command(id, action), cancellationToken)).ToHttpResult())
                .WithName($"Admin{action}{resource}")
                .WithSummary(summary)
                .RequireAdmin(Permissions.MarketingPublish)
                .Produces(StatusCodes.Status204NoContent)
                .ProducesAdminNotFound()
                .ProducesProblem(StatusCodes.Status409Conflict);
        }
    }
}
