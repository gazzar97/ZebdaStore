namespace Zebda.Api.Http;

/// <summary>
/// The caller's address as the connection gives it. Endpoints take it only from here and never from a header, because a client can
/// write any header (D-081).
/// </summary>
internal static class ClientIp
{
    /// <returns><c>null</c> = unknown. IPv4 is written as IPv4, also on a dual-stack socket.</returns>
    public static string? Of(HttpContext http)
    {
        var address = http.Connection.RemoteIpAddress;
        if (address is null)
        {
            return null;
        }

        return (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
    }
}
