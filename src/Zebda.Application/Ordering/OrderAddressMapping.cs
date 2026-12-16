using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Ordering;

/// <summary>
/// Converts between the Identity address (decimal degrees, at most 6 decimals) and the order snapshot (integer
/// microdegrees, so the Ordering domain and the checkout handler stay free of floating point).
/// </summary>
public static class OrderAddressMapping
{
    private const decimal MicrodegreesPerDegree = 1_000_000m;

    public static DeliveryAddressSnapshot ToSnapshot(OrderAddressSnapshot address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return new DeliveryAddressSnapshot(
            address.Label,
            address.Governorate,
            address.CityArea,
            address.Street,
            address.Building,
            address.Floor,
            address.Apartment,
            address.Landmark,
            ToMicrodegrees(address.Latitude),
            ToMicrodegrees(address.Longitude));
    }

    public static long? ToMicrodegrees(decimal? degrees) =>
        degrees is { } value ? (long)decimal.Round(value * MicrodegreesPerDegree, MidpointRounding.AwayFromZero) : null;

    public static decimal? ToDegrees(long? microdegrees) =>
        microdegrees is { } value ? value / MicrodegreesPerDegree : null;
}
