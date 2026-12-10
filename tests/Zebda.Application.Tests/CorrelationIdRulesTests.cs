using Zebda.Application.Common.Correlation;

namespace Zebda.Application.Tests;

public class CorrelationIdRulesTests
{
    [Theory]
    [InlineData("abc-123")]
    [InlineData("A")]
    [InlineData("a.b_c-D9")]
    public void ValidValues_AreAccepted(string value)
    {
        CorrelationIdRules.IsValid(value).ShouldBeTrue();
        CorrelationIdRules.Resolve(value).ShouldBe(value);
    }

    [Fact]
    public void SixtyFourCharacters_IsValid_SixtyFiveIsNot()
    {
        CorrelationIdRules.IsValid(new string('a', 64)).ShouldBeTrue();
        CorrelationIdRules.IsValid(new string('a', 65)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("قيمة")]
    [InlineData("a/b")]
    [InlineData("line\nbreak")]
    public void InvalidValues_AreReplaced(string? value)
    {
        CorrelationIdRules.IsValid(value).ShouldBeFalse();

        var resolved = CorrelationIdRules.Resolve(value);

        resolved.ShouldNotBe(value);
        CorrelationIdRules.IsValid(resolved).ShouldBeTrue();
    }

    [Fact]
    public void Generate_ReturnsUniqueValidIds()
    {
        var a = CorrelationIdRules.Generate();
        var b = CorrelationIdRules.Generate();

        a.ShouldNotBe(b);
        CorrelationIdRules.IsValid(a).ShouldBeTrue();
    }
}
