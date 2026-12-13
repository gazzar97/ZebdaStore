namespace Zebda.Domain.Pricing;

/// <summary>
/// Integer primitives of the pricing engine (08 §7.1). No floating point anywhere: products that can exceed
/// <see cref="long"/> (allocation of a cart-level amount) are computed in <see cref="Int128"/>.
/// </summary>
public static class PricingMath
{
    /// <summary>Basis points of 100 %.</summary>
    public const int FullBp = 10_000;

    /// <summary><c>round_half_up(amount × bp / 10 000)</c> = <c>(amount × bp + 5 000) / 10 000</c>.</summary>
    public static long PercentHalfUp(long amount, int bp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentOutOfRangeException.ThrowIfNegative(bp);
        return (long)((((Int128)amount * bp) + (FullBp / 2)) / FullBp);
    }

    /// <summary>
    /// Splits <paramref name="amount"/> over <paramref name="weights"/> by the largest-remainder method: each share is
    /// <c>⌊amount × w / Σw⌋</c>, the leftover piastres go one each to the largest fractional remainders (ties → lower
    /// index). Shares never exceed their weight and sum to <paramref name="amount"/> exactly.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A negative value, or <paramref name="amount"/> above <c>Σ weights</c>.</exception>
    public static long[] Allocate(long amount, IReadOnlyList<long> weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        Int128 total = 0;
        foreach (var weight in weights)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(weight, nameof(weights));
            total += weight;
        }

        if (amount > total)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "The amount is larger than the sum of the weights.");
        }

        var shares = new long[weights.Count];
        if (amount == 0)
        {
            return shares;
        }

        var remainders = new Int128[weights.Count];
        long allocated = 0;
        for (var i = 0; i < weights.Count; i++)
        {
            var product = (Int128)amount * weights[i];
            shares[i] = (long)(product / total);
            remainders[i] = product % total;
            allocated += shares[i];
        }

        var order = Enumerable.Range(0, weights.Count)
            .OrderByDescending(i => remainders[i])
            .ThenBy(i => i)
            .ToList();
        // Fewer leftover piastres than lines with a non-zero remainder, so each gets at most one.
        var leftover = (int)(amount - allocated);
        for (var k = 0; k < leftover; k++)
        {
            shares[order[k]]++;
        }

        return shares;
    }

    /// <summary>Global discount cap <c>⌊subtotal × bp / 10 000⌋</c> (rounded down, in the store's favour).</summary>
    public static long CapOf(long subtotal, int bp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(subtotal);
        ArgumentOutOfRangeException.ThrowIfNegative(bp);
        return (long)((Int128)subtotal * bp / FullBp);
    }
}
