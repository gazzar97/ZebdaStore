using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Api.Http.RateLimiting;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Gamification.Groups;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Gamification;

/// <summary>
/// Group orders of the signed-in customer (docs/06 §2.6); complete profile. Only the invite preview is for everybody. A command that returns the group commits first, and the
/// answer is then read like <c>GET /group-orders/{id}</c>.
/// </summary>
public static class GroupOrderEndpoints
{
    public const string Tag = "GroupOrders";

    public static IEndpointRouteBuilder MapGroupOrderEndpoints(this IEndpointRouteBuilder api)
    {
        var groups = api.MapGroup("/group-orders").WithTags(Tag);

        groups.MapPost("/", async (
                [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateGroupOrderRequest? request,
                HttpContext http,
                ICommandHandler<CreateGroupOrderCommand, Result<Guid>> handler,
                IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>> views,
                CancellationToken cancellationToken) =>
            {
                // A missing body is a missing campaign (400 errors.campaignId), not a binding failure.
                request ??= new CreateGroupOrderRequest(null);
                if (await http.ValidateAsync(request) is { } invalid)
                {
                    return invalid;
                }

                var customerId = http.User.GetSubjectId()!.Value;
                var created = await handler.HandleAsync(
                    new CreateGroupOrderCommand(customerId, http.User.GetSessionId()!.Value, ClientIp.Of(http), request.CampaignId!.Value), cancellationToken);
                return created.IsFailure
                    ? created.Error.ToProblem()
                    : (await views.HandleAsync(new GetGroupOrderQuery(customerId, created.Value), cancellationToken))
                        .ToHttpResult(group => TypedResults.Created($"/api/v1/group-orders/{group.Id}", group));
            })
            .WithName("CreateGroupOrder")
            .WithSummary("بدء طلب جماعي من السلة")
            .RequireCustomer()
            .Produces<GroupOrderResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesGroupProblems()
            .ProducesProblem(StatusCodes.Status409Conflict);

        groups.MapGet("/mine", async (
                [AsParameters] MyGroupOrdersQueryParameters parameters,
                HttpContext http,
                IQueryHandler<ListMyGroupOrdersQuery, PagedResponse<GroupOrderSummary>> handler,
                CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery(http.User.GetSubjectId()!.Value);
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("ListMyGroupOrders")
            .WithSummary("طلباتي الجماعية")
            .RequireCustomer()
            .Produces<PagedResponse<GroupOrderSummary>>()
            .ProducesValidationProblem()
            .ProducesGroupProblems();

        groups.MapGet("/{id:guid}", (Guid id, HttpContext http, IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>> views, CancellationToken cancellationToken) =>
                ViewAsync(http, id, views, cancellationToken))
            .WithName("GetGroupOrder")
            .WithSummary("الطلب الجماعي كما يراه صاحبه أو أحد الأصدقاء")
            .RequireCustomer()
            .Produces<GroupOrderResponse>()
            .ProducesGroupProblems()
            .ProducesProblem(StatusCodes.Status404NotFound);

        groups.MapGet("/invite/{code}", async (string code, IQueryHandler<GetGroupInviteQuery, Result<GroupInvitePreview>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new GetGroupInviteQuery(code), cancellationToken)).ToHttpResult())
            .WithName("GetGroupInvite")
            .WithSummary("معاينة دعوة الطلب الجماعي قبل الانضمام")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.GroupInviteLookup)
            .Produces<GroupInvitePreview>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        groups.MapPost("/invite/{code}/join", async (
                string code,
                HttpContext http,
                ICommandHandler<JoinGroupOrderCommand, Result<Guid>> handler,
                IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>> views,
                CancellationToken cancellationToken) =>
            {
                var joined = await handler.HandleAsync(
                    new JoinGroupOrderCommand(http.User.GetSubjectId()!.Value, http.User.GetSessionId()!.Value, ClientIp.Of(http), code), cancellationToken);
                return joined.IsFailure ? joined.Error.ToProblem() : await ViewAsync(http, joined.Value, views, cancellationToken);
            })
            .WithName("JoinGroupOrder")
            .WithSummary("الانضمام لطلب جماعي بكود الدعوة")
            .RequireCustomer()
            .RequireRateLimiting(RateLimitPolicies.GroupJoin)
            .Produces<GroupOrderResponse>()
            .ProducesGroupProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        groups.MapPut("/{id:guid}/items/{variantId:guid}", async (
                Guid id,
                Guid variantId,
                [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SetGroupItemRequest? request,
                HttpContext http,
                ICommandHandler<SetGroupItemCommand, Result> handler,
                IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>> views,
                CancellationToken cancellationToken) =>
            {
                // As in the cart: a missing body is a missing quantity.
                request ??= new SetGroupItemRequest(0);
                return await http.ValidateAsync(request)
                    ?? await ThenViewAsync(
                        await handler.HandleAsync(new SetGroupItemCommand(http.User.GetSubjectId()!.Value, id, variantId, request.Quantity), cancellationToken),
                        http, id, views, cancellationToken);
            })
            .WithName("SetGroupOrderItem")
            .WithSummary("تحديد كمية منتج من منتجاتي في الطلب الجماعي (إضافة أو تعديل)")
            .RequireCustomer()
            .RequireRateLimiting(RateLimitPolicies.CartAndQuote)
            .Produces<GroupOrderResponse>()
            .ProducesValidationProblem()
            .ProducesGroupProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        groups.MapDelete("/{id:guid}/items/{variantId:guid}", async (
                Guid id,
                Guid variantId,
                HttpContext http,
                ICommandHandler<RemoveGroupItemCommand, Result> handler,
                IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>> views,
                CancellationToken cancellationToken) =>
                await ThenViewAsync(
                    await handler.HandleAsync(new RemoveGroupItemCommand(http.User.GetSubjectId()!.Value, id, variantId), cancellationToken),
                    http, id, views, cancellationToken))
            .WithName("RemoveGroupOrderItem")
            .WithSummary("حذف منتج من منتجاتي في الطلب الجماعي")
            .RequireCustomer()
            .RequireRateLimiting(RateLimitPolicies.CartAndQuote)
            .Produces<GroupOrderResponse>()
            .ProducesGroupProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        groups.MapPost("/{id:guid}/leave", async (Guid id, HttpContext http, ICommandHandler<LeaveGroupOrderCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new LeaveGroupOrderCommand(http.User.GetSubjectId()!.Value, id), cancellationToken)).ToHttpResult())
            .WithName("LeaveGroupOrder")
            .WithSummary("الخروج من الطلب الجماعي")
            .RequireCustomer()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesGroupProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        groups.MapDelete("/{id:guid}/members/{memberId:guid}", async (
                Guid id,
                Guid memberId,
                HttpContext http,
                ICommandHandler<RemoveGroupMemberCommand, Result> handler,
                IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>> views,
                CancellationToken cancellationToken) =>
                await ThenViewAsync(
                    await handler.HandleAsync(new RemoveGroupMemberCommand(http.User.GetSubjectId()!.Value, id, memberId), cancellationToken),
                    http, id, views, cancellationToken))
            .WithName("RemoveGroupOrderMember")
            .WithSummary("إخراج صديق ومنتجاته من الطلب الجماعي (صاحب الطلب فقط)")
            .RequireCustomer()
            .Produces<GroupOrderResponse>()
            .ProducesGroupProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        groups.MapDelete("/{id:guid}/members/{memberId:guid}/items/{variantId:guid}", async (
                Guid id,
                Guid memberId,
                Guid variantId,
                HttpContext http,
                ICommandHandler<RemoveGroupMemberItemCommand, Result> handler,
                IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>> views,
                CancellationToken cancellationToken) =>
                await ThenViewAsync(
                    await handler.HandleAsync(new RemoveGroupMemberItemCommand(http.User.GetSubjectId()!.Value, id, memberId, variantId), cancellationToken),
                    http, id, views, cancellationToken))
            .WithName("RemoveGroupOrderMemberItem")
            .WithSummary("حذف منتج من منتجات صديق (صاحب الطلب فقط)")
            .RequireCustomer()
            .Produces<GroupOrderResponse>()
            .ProducesGroupProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        groups.MapPost("/{id:guid}/cancel", async (Guid id, HttpContext http, ICommandHandler<CancelGroupOrderCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new CancelGroupOrderCommand(http.User.GetSubjectId()!.Value, id), cancellationToken)).ToHttpResult())
            .WithName("CancelGroupOrder")
            .WithSummary("إلغاء الطلب الجماعي (صاحب الطلب فقط)")
            .RequireCustomer()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesGroupProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }

    /// <summary>The group as the caller sees it; <c>404</c> when the caller is not in it (any more).</summary>
    private static async Task<IResult> ViewAsync(
        HttpContext http, Guid id, IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>> views, CancellationToken cancellationToken) =>
        (await views.HandleAsync(new GetGroupOrderQuery(http.User.GetSubjectId()!.Value, id), cancellationToken)).ToHttpResult();

    private static async Task<IResult> ThenViewAsync(
        Result changed, HttpContext http, Guid id, IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>> views, CancellationToken cancellationToken) =>
        changed.IsFailure ? changed.ToHttpResult() : await ViewAsync(http, id, views, cancellationToken);

    /// <summary>401, 403 (incomplete profile, blocked, not the organiser) and 429.</summary>
    private static RouteHandlerBuilder ProducesGroupProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}

/// <summary>Query string of <c>GET /group-orders/mine</c> (docs/06 §2.6).</summary>
public sealed class MyGroupOrdersQueryParameters
{
    /// <summary>A <c>GroupOrderStatus</c> name (case-insensitive); documented as that enum.</summary>
    [FromQuery(Name = "status")]
    public string? Status { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public ListMyGroupOrdersQuery ToQuery(Guid customerId) => new(customerId, Status, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}
