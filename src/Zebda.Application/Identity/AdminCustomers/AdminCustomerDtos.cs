using Zebda.Application.Common.Paging;
using Zebda.Domain.Identity;
using DevicePlatform = Zebda.Application.Identity.Auth.DevicePlatform;

namespace Zebda.Application.Identity.AdminCustomers;

/// <summary>
/// <c>GET /admin/customers</c> (06 §3.4): <c>q</c> (≤ 100) an Egyptian phone in any accepted format (exact) or a name
/// part (case-insensitive); <c>status</c> a <c>CustomerStatus</c> name (case-insensitive) or empty.
/// </summary>
public sealed record AdminListCustomersQuery(string? Q = null, string? Status = null, int Page = 1, int PageSize = Paging.DefaultPageSize)
{
    public CustomerStatus? StatusFilter => CustomerStatusFilter.TryParse(Status, out var status) ? status : null;
}

/// <summary>An item of <c>GET /admin/customers</c>; the phone is masked without <c>customers.pii</c> (06 §3.3).</summary>
/// <param name="FullName"><c>null</c> until the customer completes the profile.</param>
/// <param name="TotalSpent">Σ <c>total</c> of the customer's <c>Delivered</c> orders (piastres).</param>
public sealed record AdminCustomerListItem(
    Guid Id,
    string? FullName,
    string Phone,
    CustomerStatus Status,
    int OrdersCount,
    long TotalSpent,
    DateTime? LastOrderAt,
    DateTime CreatedAt);

public sealed record AdminGetCustomerQuery(Guid Id);

/// <summary>A customer address for the admin (06 §2.2 <c>Address</c> without timestamps); masked per 06 §3.3.</summary>
public sealed record AdminCustomerAddress(
    Guid Id,
    string Label,
    string Governorate,
    string CityArea,
    string? Street,
    string? Building,
    string? Floor,
    string? Apartment,
    string? Landmark,
    decimal? Latitude,
    decimal? Longitude,
    bool IsDefault);

/// <summary>Order figures from the Ordering contract (06 §3.4).</summary>
public sealed record AdminCustomerStats(int OrdersCount, int DeliveredOrdersCount, long TotalSpent, DateTime? LastOrderAt);

/// <summary>Registered devices: how many, and their distinct platforms.</summary>
public sealed record AdminCustomerDevices(int Count, IReadOnlyList<DevicePlatform> Platforms);

/// <summary><c>GET /admin/customers/{id}</c> (06 §3.4); phone, e-mail and addresses masked without <c>customers.pii</c>.</summary>
public sealed record AdminCustomerDetails(
    Guid Id,
    string? FullName,
    string Phone,
    string? Email,
    CustomerStatus Status,
    string? BlockedReason,
    SignupChannel SignupChannel,
    DateTime CreatedAt,
    DateTime? DeletionRequestedAt,
    DateTime? FirstDeliveredOrderAt,
    IReadOnlyList<AdminCustomerAddress> Addresses,
    AdminCustomerStats Stats,
    AdminCustomerDevices Devices);

/// <summary><c>POST /admin/customers/{id}/block</c> body: <c>reason</c> required, trimmed, 1–200.</summary>
public sealed record AdminBlockCustomerRequest(string? Reason);

public sealed record AdminBlockCustomerCommand(Guid CustomerId, AdminBlockCustomerRequest Request);

public sealed record AdminUnblockCustomerCommand(Guid CustomerId);

/// <summary>Case-insensitive <c>CustomerStatus</c> names only (no numbers); empty = no filter.</summary>
public static class CustomerStatusFilter
{
    public static bool TryParse(string? value, out CustomerStatus? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var trimmed = value.Trim();
        if (trimmed.Any(char.IsDigit) || !Enum.TryParse<CustomerStatus>(trimmed, ignoreCase: true, out var parsed))
        {
            return false;
        }

        status = parsed;
        return true;
    }
}
