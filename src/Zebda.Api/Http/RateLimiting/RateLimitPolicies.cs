namespace Zebda.Api.Http.RateLimiting;

/// <summary>
/// Named rate-limit policies (docs/06 §5). P1 implements the per-IP policies <see cref="OtpRequest"/>,
/// <see cref="OtpVerify"/> and <see cref="AdminLogin"/>; the others are reserved for later phases.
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

    /// <summary>Per-IP fixed-window policies with their default limits (configurable under <c>RateLimiting:Policies:&lt;name&gt;</c>).</summary>
    public static IReadOnlyDictionary<string, (int PermitLimit, int WindowSeconds)> PerIpDefaults { get; } =
        new Dictionary<string, (int, int)>(StringComparer.Ordinal)
        {
            [OtpRequest] = (20, 3600),
            [OtpVerify] = (30, 3600),
            [AdminLogin] = (10, 900),
        };
}
