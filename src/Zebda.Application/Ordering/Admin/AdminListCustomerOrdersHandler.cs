using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Ordering.Admin;

/// <summary>
/// <c>GET /admin/customers/{id}/orders</c> (06 §3.4, A07 orders tab): Part A's admin list query filtered by
/// <c>customerId</c> (same order, paging and phone masking); an unknown customer → <c>404</c> (Identity contract).
/// </summary>
internal sealed class AdminListCustomerOrdersHandler(
    ICustomerDirectory customers,
    IQueryHandler<AdminListOrdersQuery, PagedResponse<AdminOrderListItem>> orders)
    : IQueryHandler<AdminListCustomerOrdersQuery, Result<PagedResponse<AdminOrderListItem>>>
{
    public async Task<Result<PagedResponse<AdminOrderListItem>>> HandleAsync(AdminListCustomerOrdersQuery query, CancellationToken cancellationToken)
    {
        if (!await customers.ExistsAsync(query.CustomerId, cancellationToken))
        {
            return OrderErrors.NotFound;
        }

        return await orders.HandleAsync(new AdminListOrdersQuery(CustomerId: query.CustomerId, Page: query.Page, PageSize: query.PageSize), cancellationToken);
    }
}
