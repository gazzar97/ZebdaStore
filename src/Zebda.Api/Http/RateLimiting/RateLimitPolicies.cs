namespace Zebda.Api.Http.RateLimiting;

/// <summary>
/// Named rate-limit policies (docs/06 §5). P1 implements the per-IP policies <see cref="OtpRequest"/>,
/// <see cref="OtpVerify"/> and <see cref="AdminLogin"/>, P2 adds <see cref="Images"/>, P3 the per-customer <see cref="CartAndQuote"/>, P4 <see cref="Checkout"/>; the others are reserved for later phases.
/// </summary>
public static class RateLimitPolicies
{
    public const string OtpRequest = "otp-request";
    public const string OtpVerify = "otp-verify";
    public const string AdminLogin = "admin-login";
    public const string GroupInviteLookup = "group-invite-lookup";
    public const string GroupJoin = "group-join";
    public const string CartAndQuote = "cart-quote";
    public const string Checkout = "checkout";

    /// <summary><c>GET /images/{id}/{size}</c>; its path is exempt from the global limiter.</summary>
    public const string Images = "images";

    /// <summary>Per-IP fixed-window policies with their default limits (configurable under <c>RateLimiting:Policies:&lt;name&gt;</c>).</summary>
    public static IReadOnlyDictionary<string, (int PermitLimit, int WindowSeconds)> PerIpDefaults { get; } =
        new Dictionary<string, (int, int)>(StringComparer.Ordinal)
        {
            [OtpRequest] = (20, 3600),
            [OtpVerify] = (30, 3600),
            [AdminLogin] = (10, 900),
            [Images] = (1200, 60),
        };

    /// <summary>
    /// Per-customer fixed-window policies (partitioned by the token subject, else the client IP) with their default limits;
    /// requests are also counted by the global limiter.
    /// </summary>
    public static IReadOnlyDictionary<string, (int PermitLimit, int WindowSeconds)> PerUserDefaults { get; } =
        new Dictionary<string, (int, int)>(StringComparer.Ordinal)
        {
            [CartAndQuote] = (120, 60),
            [Checkout] = (10, 60),
        };
}
