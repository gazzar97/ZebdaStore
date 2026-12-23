namespace Zebda.Domain.Common;

/// <summary>Percentages as integers, with one rounding rule for prices and rewards (08 §7.1).</summary>
public static class BasisPoints
{
    /// <summary>100 %.</summary>
    public const int Full = 10_000;

    /// <summary><c>round_half_up(amount × bp / 10 000)</c> = <c>(amount × bp + 5 000) / 10 000</c>.</summary>
    public static long HalfUp(long amount, int bp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentOutOfRangeException.ThrowIfNegative(bp);
        return (long)((((Int128)amount * bp) + (Full / 2)) / Full);
    }
}
