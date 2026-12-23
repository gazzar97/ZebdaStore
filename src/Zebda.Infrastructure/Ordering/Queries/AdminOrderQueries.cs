using Microsoft.EntityFrameworkCore;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering;
using Zebda.Domain.Common;
using Zebda.Domain.Ordering;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Ordering.Queries;

/// <summary>
/// <c>GET /admin/orders</c> (06 §3.3, also reused by <c>GET /admin/customers/{id}/orders</c> in Part B): filters, then
/// <c>q</c> tried as an Egyptian phone (exact), an order-number prefix, then a name part (case-insensitive); phones
/// masked without <c>customers.pii</c>.
/// </summary>
internal sealed class AdminListOrdersQueryHandler(ZebdaDbContext dbContext, PiiMasking masking)
    : IQueryHandler<AdminListOrdersQuery, PagedResponse<AdminOrderListItem>>
{
    public async Task<PagedResponse<AdminOrderListItem>> HandleAsync(AdminListOrdersQuery query, CancellationToken cancellationToken)
    {
        var orders = dbContext.Orders.AsNoTracking();
        var statuses = query.StatusFilter;
        if (statuses.Count > 0)
        {
            orders = orders.Where(o => statuses.Contains(o.Status));
        }

        if (query.From is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            orders = orders.Where(o => o.PlacedAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.ToUniversalTime();
            orders = orders.Where(o => o.PlacedAt < toUtc);
        }

        if (query.IsGroup is { } isGroup)
        {
            orders = isGroup ? orders.Where(o => o.GroupOrderId != null) : orders.Where(o => o.GroupOrderId == null);
        }

        if (query.CustomerId is { } customerId)
        {
            orders = orders.Where(o => o.CustomerId == customerId);
        }

        orders = ApplySearch(orders, query.Q);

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
                    o.PlacedAt,
                    o.Status,
                    o.CustomerId,
                    o.CustomerName,
                    o.CustomerPhone,
                    ItemCount = o.Items.Count,
                    o.Total,
                    IsGroup = o.GroupOrderId != null,
                })
                .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new AdminOrderListItem(
                r.Id, r.OrderNumber, r.PlacedAt.UtcDateTime, r.Status, r.CustomerId, r.CustomerName, masking.Phone(r.CustomerPhone), r.ItemCount, r.Total, r.IsGroup))
            .ToList();
        return new PagedResponse<AdminOrderListItem>(items, query.Page, query.PageSize, total);
    }

    private static IQueryable<Order> ApplySearch(IQueryable<Order> orders, string? q)
    {
        var text = q?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return orders;
        }

        if (PiiMasking.TryNormalizePhone(text) is { } phone)
        {
            return orders.Where(o => o.CustomerPhone == phone);
        }

        if (OrderNumber.SearchPrefix(text) is { } prefix)
        {
            var pattern = RawSql.EscapeLike(prefix) + "%";
            return orders.Where(o => EF.Functions.Like(o.OrderNumber, pattern, "\\"));
        }

        var name = "%" + RawSql.EscapeLike(text) + "%";
        return orders.Where(o => EF.Functions.ILike(o.CustomerName, name, "\\"));
    }
}

/// <summary>
/// <c>GET /admin/orders/{id}</c> (06 §3.3): every snapshot, PII masked per 06 §3.3, history with actor names (customer
/// snapshot name, admin full name through the Identity contract, <c>null</c> for System) and the actions the caller's
/// permissions and the state machine allow now.
/// </summary>
internal sealed class AdminGetOrderQueryHandler(ZebdaDbContext dbContext, PiiMasking masking, ICurrentActor actor, IAdminUserDirectory admins)
    : IQueryHandler<AdminGetOrderQuery, Result<AdminOrderDetails>>
{
    public async Task<Result<AdminOrderDetails>> HandleAsync(AdminGetOrderQuery query, CancellationToken cancellationToken)
    {
        var order = await OrderLoader.LoadAsync(dbContext, query.Id, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        var adminIds = order.History.Where(h => h.ActorType == OrderActorType.Admin && h.ActorId is not null).Select(h => h.ActorId!.Value).Distinct().ToList();
        var adminNames = adminIds.Count == 0 ? new Dictionary<Guid, AdminUserSummary>() : await admins.GetByIdsAsync(adminIds, cancellationToken);
        var actions = OrderStateMachine.AvailableActions(
            order.Status,
            actor.HasPermission(Permissions.OrdersStatus),
            actor.HasPermission(Permissions.OrdersCancel));

        return new AdminOrderDetails(
            order.Id,
            order.OrderNumber,
            order.Status,
            order.GroupOrderId is not null,
            order.PlacedAt.UtcDateTime,
            order.ConfirmedAt?.UtcDateTime,
            order.DeliveredAt?.UtcDateTime,
            order.CancelledAt?.UtcDateTime,
            order.ReturnedAt?.UtcDateTime,
            new AdminOrderCustomer(order.CustomerId, order.CustomerName, masking.Phone(order.CustomerPhone)),
            Address(order.DeliveryAddress, masking.CanSeePii),
            order.Notes,
            order.Items.OrderBy(i => i.Position)
                .Select(i => new AdminOrderItem(
                    i.VariantId,
                    i.ProductId,
                    i.ProductName,
                    i.VariantName,
                    i.Sku,
                    CatalogImageLinks.Thumb(i.ImageId),
                    i.Quantity,
                    i.UnitPrice,
                    i.UnitSalePrice,
                    i.LineSubtotal,
                    i.LineDiscount))
                .ToList(),
            order.Discounts.OrderBy(d => d.Position).Select(d => new AdminOrderDiscount(d.Source, d.SourceId, d.Label, d.Amount)).ToList(),
            order.Subtotal,
            order.DiscountTotal,
            order.CreditApplied,
            order.DeliveryFee,
            order.Total,
            order.PromoCode,
            order.CancellationReason,
            order.History
                .Select(h => new AdminOrderHistoryEntry(
                    h.FromStatus,
                    h.ToStatus,
                    h.ActorType,
                    h.ActorType switch
                    {
                        OrderActorType.Customer => order.CustomerName,
                        OrderActorType.Admin when h.ActorId is { } id && adminNames.TryGetValue(id, out var admin) => admin.FullName,
                        _ => null,
                    },
                    h.Reason,
                    h.CreatedAt.UtcDateTime))
                .ToList(),
            actions.NextStatuses,
            actions.CanCancel,
            actions.CanReturn);
    }

    /// <summary>06 §3.3: without <c>customers.pii</c> only label, governorate and area.</summary>
    internal static AdminOrderAddress Address(DeliveryAddressSnapshot address, bool full) => full
        ? new AdminOrderAddress(
            address.Label ?? string.Empty,
            address.Governorate,
            address.CityArea,
            address.Street,
            address.Building,
            address.Floor,
            address.Apartment,
            address.Landmark,
            OrderAddressMapping.ToDegrees(address.LatitudeMicrodegrees),
            OrderAddressMapping.ToDegrees(address.LongitudeMicrodegrees))
        : new AdminOrderAddress(address.Label ?? string.Empty, address.Governorate, address.CityArea, null, null, null, null, null, null, null);
}
