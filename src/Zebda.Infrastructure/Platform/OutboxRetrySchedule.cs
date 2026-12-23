namespace Zebda.Infrastructure.Platform;

/// <summary>Delay before the next try of a failed outbox message (05 §3.9): min(5 s × 2ⁿ, 15 min) after failure <c>n</c>.</summary>
internal static class OutboxRetrySchedule
{
    private const int BaseSeconds = 5;

    /// <summary>5 s × 2⁸ is already above <see cref="MaxDelay"/>; a larger exponent would only risk an overflow.</summary>
    private const int MaxExponent = 8;

    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(15);

    /// <param name="failedAttempts">Failed attempts so far, including the one that just failed (1 or more).</param>
    public static TimeSpan DelayAfter(int failedAttempts)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(failedAttempts);
        var delay = TimeSpan.FromSeconds(BaseSeconds * (1 << Math.Min(failedAttempts, MaxExponent)));
        return delay < MaxDelay ? delay : MaxDelay;
    }
}
