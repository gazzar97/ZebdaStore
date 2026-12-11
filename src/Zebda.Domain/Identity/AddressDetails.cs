namespace Zebda.Domain.Identity;

/// <summary>Address fields of a <see cref="CustomerAddress"/>; text is trimmed and empty optional text becomes <c>null</c>.</summary>
public sealed record AddressDetails
{
    private AddressDetails(
        string label,
        string governorate,
        string cityArea,
        string street,
        string? building,
        string? floor,
        string? apartment,
        string? landmark,
        decimal? latitude,
        decimal? longitude)
    {
        Label = label;
        Governorate = governorate;
        CityArea = cityArea;
        Street = street;
        Building = building;
        Floor = floor;
        Apartment = apartment;
        Landmark = landmark;
        Latitude = latitude;
        Longitude = longitude;
    }

    public string Label { get; }

    public string Governorate { get; }

    public string CityArea { get; }

    public string Street { get; }

    public string? Building { get; }

    public string? Floor { get; }

    public string? Apartment { get; }

    public string? Landmark { get; }

    public decimal? Latitude { get; }

    public decimal? Longitude { get; }

    /// <summary>Normalises the input (lengths and coordinates are validated by the application layer).</summary>
    public static AddressDetails Create(
        string label,
        string governorate,
        string cityArea,
        string street,
        string? building = null,
        string? floor = null,
        string? apartment = null,
        string? landmark = null,
        decimal? latitude = null,
        decimal? longitude = null) =>
        new(
            Required(label),
            Required(governorate),
            Required(cityArea),
            Required(street),
            Optional(building),
            Optional(floor),
            Optional(apartment),
            Optional(landmark),
            latitude,
            longitude);

    /// <summary>Trims and returns <c>null</c> for empty or whitespace-only text.</summary>
    public static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Required(string? value) => value?.Trim() ?? string.Empty;
}
