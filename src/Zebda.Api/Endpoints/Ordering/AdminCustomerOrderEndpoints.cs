using Microsoft.AspNetCore.Mvc;
using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Ordering;

/// <summary>
/// <c>GET /admin/customers/{id}/orders</c> (docs/06 §3.4, A07 orders tab): owned by Ordering, tagged with the customers
/// admin; needs <c>customers.read</c> (not <c>orders.read</c>).
/// </summary>
public static class AdminCustomerOrderEndpoints
{
    public static IEndpointRouteBuilder MapAdminCustomerOrderEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/admin/customers/{id:guid}/orders", async (Guid id, [AsParameters] AdminCustomerOrdersQueryParameters parameters, HttpContext http, IQueryHandler<AdminListCustomerOrdersQuery, Result<PagedResponse<AdminOrderListItem>>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery(id);
                return await http.ValidateAsync(query) ?? (await handler.HandleAsync(query, cancellationToken)).ToHttpResult();
            })
            .WithTags("AdminCustomers") // = Identity AdminCustomerEndpoints.Tag (06 §3.4 tag); modules do not reference each other's endpoints.
            .WithName("AdminListCustomerOrders")
            .WithSummary("طلبات عميل")
            .RequireAdmin(Permissions.CustomersRead)
            .Produces<PagedResponse<AdminOrderListItem>>()
            .ProducesValidationProblem()
            .ProducesAdminNotFound();

        return api;
    }
}

/// <summary>Query string of <c>GET /admin/customers/{id}/orders</c>.</summary>
public sealed class AdminCustomerOrdersQueryParameters
{
    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public AdminListCustomerOrdersQuery ToQuery(Guid customerId) => new(customerId, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}
