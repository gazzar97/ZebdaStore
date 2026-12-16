namespace Zebda.Domain.Ordering;

/// <summary>
/// The delivery address copied into the order at placement (<c>orders.delivery_address</c> jsonb, 05 §3.5). Coordinates
/// are kept as integer millionths of a degree (the address columns have at most 6 decimals, so the value is exact and
/// the Ordering domain stays free of floating point); the JSON column stores them as decimal degrees.
/// </summary>
public sealed record DeliveryAddressSnapshot(
    string? Label,
    string Governorate,
    string CityArea,
    string? Street,
    string? Building,
    string? Floor,
    string? Apartment,
    string? Landmark,
    long? LatitudeMicrodegrees,
    long? LongitudeMicrodegrees)
{
    /// <summary>What anonymisation keeps (05 §3.5): governorate and area only.</summary>
    public DeliveryAddressSnapshot Anonymized() => new(null, Governorate, CityArea, null, null, null, null, null, null, null);
}
