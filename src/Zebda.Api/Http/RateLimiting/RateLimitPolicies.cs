namespace Zebda.Api.Http.RateLimiting;

/// <summary>
/// Named rate-limit policies (docs/06 §5). Only the global default limiter exists in P0; the names below are
/// reserved for the endpoints that will use them.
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
}
