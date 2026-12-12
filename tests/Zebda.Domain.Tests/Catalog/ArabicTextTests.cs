using Zebda.Domain.Catalog;

namespace Zebda.Domain.Tests.Catalog;

public class ArabicTextTests
{
    [Theory]
    [InlineData("أَحْمَد", "احمد")]
    [InlineData("إسكندرية", "اسكندريه")]
    [InlineData("آيس كريم", "ايس كريم")]
    [InlineData("ٱلبن", "البن")]
    [InlineData("مستشفى", "مستشفي")]
    [InlineData("جبنة", "جبنه")]
    [InlineData("شـــاي", "شاي")]
    [InlineData("زبادي ١٢٣", "زبادي 123")]
    [InlineData("لبن ۴۵", "لبن 45")]
    [InlineData("  Nescafe   GOLD ", "nescafe gold")]
    [InlineData("مؤسسة", "مؤسسه")]
    [InlineData("شئون", "شئون")]
    [InlineData("قهوةٰ", "قهوه")]
    [InlineData("خبز\tبلدي\n", "خبز بلدي")]
    public void Normalize_FollowsTheDocumentedRules(string input, string expected) =>
        ArabicText.Normalize(input).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ـ")]
    public void Normalize_EmptyOrMarksOnly_IsEmpty(string? input) =>
        ArabicText.Normalize(input).ShouldBe(string.Empty);

    [Fact]
    public void Tokens_SplitTheNormalisedText()
    {
        ArabicText.Tokens("  بيضاء   جبنة ").ShouldBe(["بيضاء", "جبنه"]);
        ArabicText.Tokens("ـ").ShouldBeEmpty();
        ArabicText.Tokens(null).ShouldBeEmpty();
    }
}
