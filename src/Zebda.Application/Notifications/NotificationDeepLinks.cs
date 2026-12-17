namespace Zebda.Application.Notifications;

/// <summary>
/// The deep-link allow-list of 06 §2.2: <c>/orders/{id}</c>, <c>/orders</c>, <c>/notifications</c>, <c>/cart</c>,
/// <c>/home</c> (P5 adds <c>/group-orders/{id}</c> and <c>/rewards</c>). Every stored notification and every push
/// carries a link that passes <see cref="IsAllowed"/>; the app ignores anything else.
/// </summary>
public static class NotificationDeepLinks
{
    /// <summary>Paths without a parameter.</summary>
    public static IReadOnlyList<string> StaticPaths { get; } = ["/orders", "/notifications", "/cart", "/home"];

    /// <summary>Prefixes followed by exactly one id (a UUID in the canonical <c>D</c> format).</summary>
    public static IReadOnlyList<string> IdPrefixes { get; } = ["/orders/"];

    public static bool IsAllowed(string? deepLink)
    {
        if (string.IsNullOrEmpty(deepLink))
        {
            return false;
        }

        if (StaticPaths.Contains(deepLink, StringComparer.Ordinal))
        {
            return true;
        }

        foreach (var prefix in IdPrefixes)
        {
            if (deepLink.StartsWith(prefix, StringComparison.Ordinal)
                && deepLink.Length == prefix.Length + 36
                && Guid.TryParseExact(deepLink.AsSpan(prefix.Length), "D", out _))
            {
                return true;
            }
        }

        return false;
    }
}
