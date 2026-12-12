using Zebda.Domain.Catalog;

namespace Zebda.Domain.Tests.Catalog;

public class SkuTests
{
    [Theory]
    [InlineData(" che-white.250_a ", "CHE-WHITE.250_A")]
    [InlineData("a", "A")]
    public void Normalize_TrimsAndUppercases(string input, string expected) => Sku.Normalize(input).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("CHE 250")]
    [InlineData("جبن-1")]
    [InlineData("CHE/250")]
    public void Normalize_InvalidIsNull(string? input)
    {
        Sku.Normalize(input).ShouldBeNull();
        Sku.IsValid(input).ShouldBeFalse();
    }

    [Fact]
    public void MaxLengthIs40()
    {
        Sku.IsValid(new string('A', 40)).ShouldBeTrue();
        Sku.IsValid(new string('A', 41)).ShouldBeFalse();
    }
}
