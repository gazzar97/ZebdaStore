using Zebda.Application.Identity.Auth;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Profile;

/// <summary><c>GET /me</c> (docs/06 §2.2); <c>phone</c> is the caller's own number, unmasked.</summary>
/// <param name="PasswordSet">Whether the customer has a password (D-055); lets the app restore its "create password" guard.</param>
/// <param name="Rewards">Same values as <c>GET /me/rewards</c>; zeros without credit.</param>
public sealed record MeResponse(
    Guid Id, string Phone, string? FullName, string? Email, bool ProfileComplete, bool PasswordSet, MeRewards Rewards, DateTime CreatedAt)
{
    public static MeResponse From(Customer customer, RewardBalance rewards)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(rewards);
        return new MeResponse(
            customer.Id,
            customer.PhoneE164,
            customer.FullName,
            customer.Email,
            customer.ProfileComplete,
            customer.PasswordSet,
            new MeRewards(rewards.Available, rewards.Pending),
            customer.CreatedAt.UtcDateTime);
    }
}

/// <summary>Reward credit summary in piastres; neither value is ever negative.</summary>
public sealed record MeRewards(long Available, long Pending);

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

/// <summary><c>PUT /me/password</c> body (D-055). <c>currentPassword</c> is optional in the contract, hence last with a default.</summary>
/// <param name="NewPassword">8–128 characters, used as sent (not trimmed); Arabic-Indic digits are stored as ASCII.</param>
/// <param name="CurrentPassword">
/// Needed only when the customer already has a password and the session was not started by OTP verify in the last
/// 10 minutes; otherwise ignored. At most 128 characters.
/// </param>
public sealed record SetMyPasswordRequest(string NewPassword, string? CurrentPassword = null);

/// <param name="SessionId">The calling session (<c>sid</c>), kept when the other sessions are revoked.</param>
/// <param name="OtpSignedInAt">The token's <c>auth_time</c> when its <c>amr</c> contains <c>otp</c>, else <c>null</c>.</param>
public sealed record SetMyPasswordCommand(Guid CustomerId, Guid SessionId, DateTimeOffset? OtpSignedInAt, SetMyPasswordRequest Request);
