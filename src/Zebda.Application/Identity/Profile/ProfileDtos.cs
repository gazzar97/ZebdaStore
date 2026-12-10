using Zebda.Application.Identity.Auth;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Profile;

/// <summary><c>GET /me</c> (docs/06 §2.2); <c>phone</c> is the caller's own number, unmasked.</summary>
public sealed record MeResponse(Guid Id, string Phone, string? FullName, string? Email, bool ProfileComplete, DateTime CreatedAt)
{
    public static MeResponse From(Customer customer)
    {
        ArgumentNullException.ThrowIfNull(customer);
        return new MeResponse(customer.Id, customer.PhoneE164, customer.FullName, customer.Email, customer.ProfileComplete, customer.CreatedAt.UtcDateTime);
    }
}

/// <param name="FullName">2–100 characters after trimming and collapsing whitespace.</param>
/// <param name="Email">Optional; <c>null</c> or empty clears it.</param>
public sealed record UpdateMeRequest(string FullName, string? Email = null);

/// <summary>Address payload of <c>POST</c>/<c>PUT /me/addresses</c>.</summary>
public sealed record AddressRequest(
    string Label,
    string Governorate,
    string CityArea,
    string Street,
    string? Building = null,
    string? Floor = null,
    string? Apartment = null,
    string? Landmark = null,
    decimal? Latitude = null,
    decimal? Longitude = null,
    bool IsDefault = false)
{
    public AddressDetails ToDetails() =>
        AddressDetails.Create(Label, Governorate, CityArea, Street, Building, Floor, Apartment, Landmark, Latitude, Longitude);
}

public sealed record AddressResponse(
    Guid Id,
    string Label,
    string Governorate,
    string CityArea,
    string Street,
    string? Building,
    string? Floor,
    string? Apartment,
    string? Landmark,
    decimal? Latitude,
    decimal? Longitude,
    bool IsDefault,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static AddressResponse From(CustomerAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return new AddressResponse(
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
            address.IsDefault,
            address.CreatedAt.UtcDateTime,
            address.UpdatedAt.UtcDateTime);
    }
}

/// <param name="FcmToken">Push token; <c>null</c> clears it.</param>
public sealed record RegisterDeviceRequest(string DeviceId, Auth.DevicePlatform Platform, string? FcmToken = null);

public sealed record GetMeQuery(Guid CustomerId);

public sealed record UpdateMeCommand(Guid CustomerId, UpdateMeRequest Request);

public sealed record DeleteMeCommand(Guid CustomerId);

public sealed record ListAddressesQuery(Guid CustomerId);

public sealed record CreateAddressCommand(Guid CustomerId, AddressRequest Request);

public sealed record UpdateAddressCommand(Guid CustomerId, Guid AddressId, AddressRequest Request);

public sealed record DeleteAddressCommand(Guid CustomerId, Guid AddressId);

public sealed record RegisterDeviceCommand(Guid CustomerId, RegisterDeviceRequest Request);
