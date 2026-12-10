using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>A delivery address of a <see cref="Customer"/> (changed only through the aggregate).</summary>
public sealed class CustomerAddress : Entity
{
    private CustomerAddress()
    {
    }

    internal CustomerAddress(Guid customerId, AddressDetails details, bool isDefault, DateTimeOffset now)
    {
        CustomerId = customerId;
        Apply(details);
        IsDefault = isDefault;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid CustomerId { get; private set; }

    public string Label { get; private set; } = string.Empty;

    public string Governorate { get; private set; } = string.Empty;

    public string CityArea { get; private set; } = string.Empty;

    public string Street { get; private set; } = string.Empty;

    public string? Building { get; private set; }

    public string? Floor { get; private set; }

    public string? Apartment { get; private set; }

    public string? Landmark { get; private set; }

    public decimal? Latitude { get; private set; }

    public decimal? Longitude { get; private set; }

    public bool IsDefault { get; internal set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; internal set; }

    internal void Update(AddressDetails details, DateTimeOffset now)
    {
        Apply(details);
        UpdatedAt = now;
    }

    private void Apply(AddressDetails details)
    {
        Label = details.Label;
        Governorate = details.Governorate;
        CityArea = details.CityArea;
        Street = details.Street;
        Building = details.Building;
        Floor = details.Floor;
        Apartment = details.Apartment;
        Landmark = details.Landmark;
        Latitude = details.Latitude;
        Longitude = details.Longitude;
    }
}
