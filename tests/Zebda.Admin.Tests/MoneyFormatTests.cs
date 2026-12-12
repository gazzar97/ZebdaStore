using Zebda.Admin.Components.Shared;

namespace Zebda.Admin.Tests;

/// <summary>AC 25: piastres ↔ EGP display and input (docs/13 §10).</summary>
public sealed class MoneyFormatTests
{
    [Theory]
    [InlineData(125000L, "1,250.00 ج.م")]
    [InlineData(4500L, "45.00 ج.م")]
    [InlineData(-500L, "\u2066-5.00\u2069 ج.م")]
    [InlineData(0L, "0.00 ج.م")]
    [InlineData(5L, "0.05 ج.م")]
    [InlineData(long.MinValue, "\u2066-92,233,720,368,547,758.08\u2069 ج.م")]
    public void Format_UsesTwoDecimalsAndTheCurrency(long piastres, string expected) => MoneyFormat.Format(piastres).ShouldBe(expected);

    [Fact]
    public void NullableAndRange_HaveDashes()
    {
        MoneyFormat.Format((long?)null).ShouldBe("—");
        MoneyFormat.Range(null, null).ShouldBe("—");
        MoneyFormat.Range(4500, 4500).ShouldBe("45.00 ج.م");
        MoneyFormat.Range(4500, 9000).ShouldBe("45.00 ج.م – 90.00 ج.م");
        MoneyFormat.Range(null, 9000).ShouldBe("90.00 ج.م");
    }

    [Theory]
    [InlineData("45.5", 4550L)]
    [InlineData("45", 4500L)]
    [InlineData(" 0.01 ", 1L)]
    [InlineData("٤٥٫٥", 4550L)]
    [InlineData("1000000", 100000000L)]
    public void TryParseEgp_AcceptsUpToTwoDecimals(string text, long expected)
    {
        MoneyFormat.TryParseEgp(text, out var piastres).ShouldBeTrue();
        piastres.ShouldBe(expected);
    }

    [Theory]
    [InlineData("45.555")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("1,000")]
    public void TryParseEgp_RejectsInvalidAmounts(string? text) => MoneyFormat.TryParseEgp(text, out _).ShouldBeFalse();

    [Fact]
    public void ToEgpInput_IsInvariant() => MoneyFormat.ToEgpInput(4550).ShouldBe("45.50");
}
