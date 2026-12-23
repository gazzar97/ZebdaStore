using Microsoft.EntityFrameworkCore;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Common.Paging;
using Zebda.Application.Ordering;
using Zebda.Domain.Common;
using Zebda.Domain.Ordering;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Ordering.Queries;

/// <summary><c>GET /orders</c> (06 §2.5): the caller's orders as payer, newest first (<c>placedAt</c> desc, then id).</summary>
internal sealed class ListOrdersQueryHandler(ZebdaDbContext dbContext) : IQueryHandler<ListOrdersQuery, PagedResponse<OrderSummary>>
{
    public async Task<PagedResponse<OrderSummary>> HandleAsync(ListOrdersQuery query, CancellationToken cancellationToken)
    {
        var orders = dbContext.Orders.AsNoTracking().Where(o => o.CustomerId == query.CustomerId);
        if (query.StatusFilter is { } status)
        {
            orders = orders.Where(o => o.Status == status);
        }

        var total = await orders.CountAsync(cancellationToken);
        var rows = Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset
            ? []
            : await orders
                .OrderByDescending(o => o.PlacedAt).ThenByDescending(o => o.Id)
                .Skip(offset).Take(query.PageSize)
                .Select(o => new
                {
                    o.Id,
                    o.OrderNumber,
                    o.Status,
                    o.PlacedAt,
                    o.Total,
                    ItemCount = o.Items.Count,
                    FirstImageId = o.Items.OrderBy(i => i.Position).Select(i => i.ImageId).FirstOrDefault(),
                })
                .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new OrderSummary(r.Id, r.OrderNumber, r.Status, r.PlacedAt.UtcDateTime, r.Total, r.ItemCount, CatalogImageLinks.Thumb(r.FirstImageId)))
            .ToList();
        return new PagedResponse<OrderSummary>(items, query.Page, query.PageSize, total);
    }
}

/// <summary>
/// <c>GET /orders/{id}</c> (06 §2.5): snapshots only, no coordinates or address id, timeline without actors or reasons,
/// <c>cancellationReason</c> only for the customer's own cancellation (D-051). Another customer's order → 404.
/// </summary>
internal sealed class GetOrderQueryHandler(ZebdaDbContext dbContext) : IQueryHandler<GetOrderQuery, Result<OrderDetails>>
{
    public async Task<Result<OrderDetails>> HandleAsync(GetOrderQuery query, CancellationToken cancellationToken)
    {
        var order = await OrderLoader.LoadAsync(dbContext, query.OrderId, cancellationToken);
        if (order is null || order.CustomerId != query.CustomerId)
        {
            return OrderErrors.NotFound;
        }

        var address = order.DeliveryAddress;
        return new OrderDetails(
            order.Id,
            order.OrderNumber,
            order.Status,
            order.PlacedAt.UtcDateTime,
            order.Items.OrderBy(i => i.Position)
                .Select(i => new OrderItemResponse(
                    i.VariantId, i.ProductId, i.ProductName, i.VariantName, CatalogImageLinks.Thumb(i.ImageId), i.Quantity, i.UnitPrice, i.UnitSalePrice, i.LineSubtotal))
                .ToList(),
            order.Discounts.OrderBy(d => d.Position).Select(d => new OrderDiscountResponse(d.Source, d.Label, d.Amount)).ToList(),
            order.Subtotal,
            order.DiscountTotal,
            order.CreditApplied,
            order.DeliveryFee,
            order.Total,
            order.PromoCode,
            order.Notes,
            new OrderAddressResponse(
                address.Label ?? string.Empty,
                address.Governorate,
                address.CityArea,
                address.Street,
                address.Building,
                address.Floor,
                address.Apartment,
                address.Landmark),
            order.History.Select(h => new OrderTimelineEntry(h.ToStatus, h.CreatedAt.UtcDateTime)).ToList(),
            OrderStateMachine.CanCustomerCancel(order.Status),
            order.CancelledByCustomer ? order.CancellationReason : null);
    }
}

/// <summary>Loads one order with its lines, discounts and history (history in time order), without tracking.</summary>
internal static class OrderLoader
{
    public static async Task<Order?> LoadAsync(ZebdaDbContext dbContext, Guid id, CancellationToken cancellationToken) =>
        await dbContext.Orders.AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.Discounts)
            .Include(o => o.History.OrderBy(h => h.CreatedAt).ThenBy(h => h.Id))
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
}
