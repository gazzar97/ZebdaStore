using Zebda.Domain.Pricing;

namespace Zebda.Domain.Tests.Pricing;

public class PromoCodeFormatTests
{
    [Theory]
    [InlineData(" zebda 10 ", "ZEBDA10")]
    [InlineData("ZEBDA١٠", "ZEBDA10")]
    [InlineData("zebda۱۰", "ZEBDA10")]
    [InlineData("zebda10", "ZEBDA10")]
    [InlineData("abc", "ABC")]
    [InlineData("A1B2C3D4E5F6G7H8I9J0", "A1B2C3D4E5F6G7H8I9J0")]
    [InlineData("\tz e b\nda", "ZEBDA")]
    public void Normalize_TrimsRemovesSpacesConvertsDigitsAndUpperCases(string input, string expected) =>
        PromoCodeFormat.Normalize(input).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AB")]
    [InlineData("ZEBDA-10")]
    [InlineData("كود10")]
    [InlineData("A1B2C3D4E5F6G7H8I9J0K")]
    [InlineData("ZEBDA_10")]
    public void Normalize_RejectsInvalidCodes(string? input) =>
        PromoCodeFormat.Normalize(input).ShouldBeNull();

    [Fact]
    public void GeneratedAlphabet_HasNoAmbiguousCharacters()
    {
        PromoCodeFormat.GeneratedAlphabet.Length.ShouldBe(32);
        PromoCodeFormat.GeneratedAlphabet.ShouldNotContain('0');
        PromoCodeFormat.GeneratedAlphabet.ShouldNotContain('O');
        PromoCodeFormat.GeneratedAlphabet.ShouldNotContain('1');
        PromoCodeFormat.GeneratedAlphabet.ShouldNotContain('I');
    }
}
