using Microsoft.AspNetCore.Mvc;
using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Rewards.Customer;

namespace Zebda.Api.Endpoints.Rewards;

/// <summary>The customer's reward credit (docs/06 §2.2, PRF-05); customer token with a complete profile, default limiter.</summary>
public static class RewardEndpoints
{
    public const string Tag = "Rewards";

    public static IEndpointRouteBuilder MapRewardEndpoints(this IEndpointRouteBuilder api)
    {
        var rewards = api.MapGroup("/me/rewards").WithTags(Tag);

        rewards.MapGet("/", async (HttpContext http, IQueryHandler<GetMyRewardsQuery, MyRewardsResponse> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new GetMyRewardsQuery(http.User.GetSubjectId()!.Value), cancellationToken)))
            .WithName("GetMyRewards")
            .WithSummary("رصيد مكافآتي")
            .RequireCustomer()
            .Produces<MyRewardsResponse>()
            .ProducesRewardProblems();

        rewards.MapGet("/ledger", async ([AsParameters] RewardLedgerQueryParameters parameters, HttpContext http, IQueryHandler<ListMyRewardLedgerQuery, PagedResponse<RewardLedgerItem>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery(http.User.GetSubjectId()!.Value);
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("ListMyRewardLedger")
            .WithSummary("سجل رصيد مكافآتي")
            .RequireCustomer()
            .Produces<PagedResponse<RewardLedgerItem>>()
            .ProducesValidationProblem()
            .ProducesRewardProblems();

        return api;
    }

    /// <summary>401, 403 (incomplete profile, blocked) and 429.</summary>
    private static RouteHandlerBuilder ProducesRewardProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}

/// <summary>Query string of <c>GET /me/rewards/ledger</c> (docs/06 §2.2) and of the admin ledger (§3.4).</summary>
public sealed class RewardLedgerQueryParameters
{
    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public ListMyRewardLedgerQuery ToQuery(Guid customerId) => new(customerId, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}
