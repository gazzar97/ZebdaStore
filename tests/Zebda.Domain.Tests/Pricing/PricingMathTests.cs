using Zebda.Domain.Pricing;

namespace Zebda.Domain.Tests.Pricing;

/// <summary>08 §7.1 primitives (written before <see cref="PricingMath"/>).</summary>
public class PricingMathTests
{
    [Theory]
    [InlineData(1005, 1000, 101)]
    [InlineData(1004, 1000, 100)]
    [InlineData(6400, 1000, 640)]
    [InlineData(5760, 1000, 576)]
    [InlineData(5, 1000, 1)]
    [InlineData(4, 1000, 0)]
    [InlineData(0, 1000, 0)]
    [InlineData(12345, 10_000, 12345)]
    [InlineData(12345, 0, 0)]
    public void PercentHalfUp_RoundsHalfUpToThePiastre(long amount, int bp, long expected) =>
        PricingMath.PercentHalfUp(amount, bp).ShouldBe(expected);

    [Fact]
    public void PercentHalfUp_HandlesTheLargestCartWithoutOverflow() =>
        PricingMath.PercentHalfUp(5_000_000_000_000, 9_999).ShouldBe(4_999_500_000_000);

    [Fact]
    public void Allocate_UsesLargestRemainder() =>
        PricingMath.Allocate(1000, [3333, 3333, 3334]).ShouldBe([333, 333, 334]);

    [Fact]
    public void Allocate_TiesGoToTheEarlierPosition() =>
        PricingMath.Allocate(1, [100, 100, 100]).ShouldBe([1, 0, 0]);

    [Fact]
    public void Allocate_ProportionalShares() =>
        PricingMath.Allocate(1000, [1500, 500]).ShouldBe([750, 250]);

    [Fact]
    public void Allocate_ExactAmountReturnsTheWeights() =>
        PricingMath.Allocate(30, [10, 0, 20]).ShouldBe([10, 0, 20]);

    [Fact]
    public void Allocate_ZeroAmountOrZeroWeights_GivesZeros()
    {
        PricingMath.Allocate(0, [10, 20]).ShouldBe([0, 0]);
        PricingMath.Allocate(0, [0, 0]).ShouldBe([0, 0]);
        PricingMath.Allocate(0, []).ShouldBeEmpty();
    }

    [Fact]
    public void Allocate_LargeAmountsDoNotOverflow()
    {
        var shares = PricingMath.Allocate(4_999_999_999_999, [99_900_000_000, 4_900_099_999_999]);

        shares.Sum().ShouldBe(4_999_999_999_999);
        shares[0].ShouldBeLessThanOrEqualTo(99_900_000_000);
    }

    [Fact]
    public void Allocate_RejectsAnAmountAboveTheWeightsOrNegativeValues()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => PricingMath.Allocate(31, [10, 20]));
        Should.Throw<ArgumentOutOfRangeException>(() => PricingMath.Allocate(1, [-1, 20]));
        Should.Throw<ArgumentOutOfRangeException>(() => PricingMath.Allocate(-1, [1]));
        Should.Throw<ArgumentNullException>(() => PricingMath.Allocate(1, null!));
    }

    [Theory]
    [InlineData(10_000, 3000, 3000)]
    [InlineData(19_999, 3000, 5999)]
    [InlineData(3, 3333, 0)]
    [InlineData(10_000, 0, 0)]
    [InlineData(10_000, 10_000, 10_000)]
    public void CapOf_RoundsDown(long subtotal, int bp, long expected) =>
        PricingMath.CapOf(subtotal, bp).ShouldBe(expected);
}
