using Microsoft.EntityFrameworkCore;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.AdminCustomers;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;
using ApiPlatform = Zebda.Application.Identity.Auth.DevicePlatform;

namespace Zebda.Infrastructure.Identity.Queries;

/// <summary>
/// <c>GET /admin/customers</c> (06 §3.4, A07): <c>q</c> tried as an Egyptian phone in any accepted format (exact
/// <c>phone_e164</c>; allowed without <c>customers.pii</c>, the result stays masked), else a name part
/// (<c>ILIKE %q%</c>, escaped); <c>status</c>; <c>createdAt</c> desc, then id desc; stats from one grouped Ordering
/// contract call per page; phones masked without <c>customers.pii</c> (06 §3.3).
/// </summary>
internal sealed class AdminListCustomersQueryHandler(ZebdaDbContext dbContext, PiiMasking masking, ICustomerOrderStats orderStats)
    : IQueryHandler<AdminListCustomersQuery, PagedResponse<AdminCustomerListItem>>
{
    public async Task<PagedResponse<AdminCustomerListItem>> HandleAsync(AdminListCustomersQuery query, CancellationToken cancellationToken)
    {
        var customers = dbContext.Customers.AsNoTracking();
        if (query.StatusFilter is { } status)
        {
            customers = customers.Where(c => c.Status == status);
        }

        customers = ApplySearch(customers, query.Q);

        var total = await customers.CountAsync(cancellationToken);
        var rows = Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset
            ? []
            : await customers
                .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
                .Skip(offset).Take(query.PageSize)
                .Select(c => new { c.Id, c.FullName, c.PhoneE164, c.Status, c.CreatedAt })
                .ToListAsync(cancellationToken);

        var stats = rows.Count == 0
            ? new Dictionary<Guid, CustomerOrderStats>()
            : await orderStats.GetAsync(rows.Select(r => r.Id).ToList(), cancellationToken);

        var items = rows
            .Select(r =>
            {
                var s = stats.GetValueOrDefault(r.Id) ?? CustomerOrderStats.None;
                return new AdminCustomerListItem(
                    r.Id, r.FullName, masking.Phone(r.PhoneE164), r.Status, s.OrdersCount, s.DeliveredTotal, s.LastOrderAt?.UtcDateTime, r.CreatedAt.UtcDateTime);
            })
            .ToList();
        return new PagedResponse<AdminCustomerListItem>(items, query.Page, query.PageSize, total);
    }

    private static IQueryable<Customer> ApplySearch(IQueryable<Customer> customers, string? q)
    {
        var text = q?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return customers;
        }

        if (PiiMasking.TryNormalizePhone(text) is { } phone)
        {
            return customers.Where(c => c.PhoneE164 == phone);
        }

        var name = "%" + RawSql.EscapeLike(text) + "%";
        return customers.Where(c => c.FullName != null && EF.Functions.ILike(c.FullName, name, "\\"));
    }
}

/// <summary>
/// <c>GET /admin/customers/{id}</c> (06 §3.4): profile, addresses (default first, then newest; masked per 06 §3.3),
/// stats from the Ordering contract and devices (count, distinct platforms). Unknown id → 404.
/// </summary>
internal sealed class AdminGetCustomerQueryHandler(ZebdaDbContext dbContext, PiiMasking masking, ICustomerOrderStats orderStats)
    : IQueryHandler<AdminGetCustomerQuery, Result<AdminCustomerDetails>>
{
    public async Task<Result<AdminCustomerDetails>> HandleAsync(AdminGetCustomerQuery query, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers.AsNoTracking()
            .Include(c => c.Addresses)
            .FirstOrDefaultAsync(c => c.Id == query.Id, cancellationToken);
        if (customer is null)
        {
            return IdentityErrors.NotFound;
        }

        var platforms = await dbContext.CustomerDevices.AsNoTracking()
            .Where(d => d.CustomerId == customer.Id)
            .Select(d => d.Platform)
            .ToListAsync(cancellationToken);
        var stats = (await orderStats.GetAsync([customer.Id], cancellationToken)).GetValueOrDefault(customer.Id) ?? CustomerOrderStats.None;
        var full = masking.CanSeePii;

        return new AdminCustomerDetails(
            customer.Id,
            customer.FullName,
            masking.Phone(customer.PhoneE164),
            masking.Email(customer.Email),
            customer.Status,
            customer.BlockedReason,
            customer.SignupChannel,
            customer.CreatedAt.UtcDateTime,
            customer.DeletionRequestedAt?.UtcDateTime,
            customer.FirstDeliveredOrderAt?.UtcDateTime,
            customer.Addresses
                .OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                .Select(a => Address(a, full))
                .ToList(),
            new AdminCustomerStats(stats.OrdersCount, stats.DeliveredOrdersCount, stats.DeliveredTotal, stats.LastOrderAt?.UtcDateTime),
            new AdminCustomerDevices(platforms.Count, platforms.Distinct().Order().Select(ToApi).ToList()));
    }

    /// <summary>06 §3.3: without <c>customers.pii</c> only label, governorate and area (plus id and default flag).</summary>
    internal static AdminCustomerAddress Address(CustomerAddress address, bool full) => full
        ? new AdminCustomerAddress(
            address.Id,
            address.Label,
            address.Governorate,
            address.CityArea,
            address.Street,
            address.Building,
            address.Floor,
            address.Apartment,
            address.Landmark,
            address.Latitude,
            address.Longitude,
            address.IsDefault)
        : new AdminCustomerAddress(address.Id, address.Label, address.Governorate, address.CityArea, null, null, null, null, null, null, null, address.IsDefault);

    private static ApiPlatform ToApi(DevicePlatform platform) => platform switch
    {
        DevicePlatform.Ios => ApiPlatform.Ios,
        DevicePlatform.Web => ApiPlatform.Web,
        _ => ApiPlatform.Android,
    };
}
