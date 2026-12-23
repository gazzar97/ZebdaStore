using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Api.Http.Idempotency;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Rewards.Admin;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Rewards;

/// <summary>A customer's reward credit in the admin (docs/06 §3.4, A07): ledger and adjustments, tagged with the customers admin.</summary>
public static class AdminRewardEndpoints
{
    public static IEndpointRouteBuilder MapAdminRewardEndpoints(this IEndpointRouteBuilder api)
    {
        var rewards = api.MapGroup("/admin/customers/{id:guid}/rewards")
            .WithTags("AdminCustomers"); // = Identity AdminCustomerEndpoints.Tag; modules do not reference each other's endpoints.

        rewards.MapGet("/ledger", async (Guid id, [AsParameters] RewardLedgerQueryParameters parameters, HttpContext http, IQueryHandler<GetCustomerRewardLedgerQuery, Result<AdminCustomerRewardsResponse>> handler, CancellationToken cancellationToken) =>
            {
                var query = new GetCustomerRewardLedgerQuery(id, parameters.Page ?? 1, parameters.PageSize ?? Paging.DefaultPageSize);
                return await http.ValidateAsync(query) ?? (await handler.HandleAsync(query, cancellationToken)).ToHttpResult();
            })
            .WithName("AdminGetCustomerRewards")
            .WithSummary("رصيد مكافآت عميل وحركاته")
            .RequireAdmin(Permissions.CustomersRead)
            .Produces<AdminCustomerRewardsResponse>()
            .ProducesValidationProblem()
            .ProducesAdminNotFound();

        rewards.MapPost("/adjustments", async (Guid id, AdjustRewardsRequest request, HttpContext http, ICommandHandler<AdjustRewardsCommand, Result<AdminRewardLedgerItem>> handler, CancellationToken cancellationToken) =>
            {
                var key = http.Items[IdempotencyFilter.ItemKey] as string
                    ?? throw new InvalidOperationException("The idempotency filter runs before the handler.");
                var result = await handler.HandleAsync(new AdjustRewardsCommand(id, Guid.Parse(key), request), cancellationToken);
                return result.ToHttpResult(item => TypedResults.Created($"/api/v1/admin/customers/{id}/rewards/ledger", item));
            })
            .WithName("AdminAdjustCustomerRewards")
            .WithSummary("إضافة أو خصم رصيد مكافآت")
            .RequireAdmin(Permissions.RewardsAdjust)
            .RequireIdempotencyKey()
            .WithValidation<AdjustRewardsRequest>()
            .Produces<AdminRewardLedgerItem>(StatusCodes.Status201Created)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return api;
    }
}
