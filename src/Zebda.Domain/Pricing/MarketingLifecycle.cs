using Zebda.Domain.Common;

namespace Zebda.Domain.Pricing;

/// <summary>
/// Shared lifecycle of promotions and promo codes (06 §3.5, D-045): <c>activate</c> Draft/Paused → Active,
/// <c>pause</c> Active → Paused, <c>end</c> Draft/Active/Paused → Ended (terminal). Repeating the current state is a
/// no-op; activate/pause of Ended and pause of Draft are <c>pricing.status_transition_invalid</c>.
/// </summary>
public static class MarketingLifecycle
{
    /// <returns>The new status (unchanged for a no-op), or the transition error.</returns>
    public static Result<MarketingStatus> Activate(MarketingStatus current) => current switch
    {
        MarketingStatus.Ended => PricingErrors.StatusTransitionInvalid,
        _ => MarketingStatus.Active,
    };

    public static Result<MarketingStatus> Pause(MarketingStatus current) => current switch
    {
        MarketingStatus.Active or MarketingStatus.Paused => MarketingStatus.Paused,
        _ => PricingErrors.StatusTransitionInvalid,
    };

    public static Result<MarketingStatus> End(MarketingStatus current) => MarketingStatus.Ended;

    /// <summary><c>Active</c> and <c>startsAt ≤ now &lt; endsAt</c> (open end when <c>null</c>).</summary>
    public static bool IsLive(MarketingStatus status, DateTimeOffset startsAt, DateTimeOffset? endsAt, DateTimeOffset now) =>
        status == MarketingStatus.Active && startsAt <= now && (endsAt is null || now < endsAt);
}
