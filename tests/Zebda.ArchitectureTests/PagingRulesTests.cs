using System.Text.RegularExpressions;

namespace Zebda.ArchitectureTests;

/// <summary>P5 B1b, AC 10: a page offset overflows <c>int</c>, so only <c>Paging.OffsetOf</c> calculates it.</summary>
public partial class PagingRulesTests
{
    [Fact]
    public void PageOffsets_AreCalculatedOnlyInPaging()
    {
        var source = Path.Combine(RepositoryRoot.Path, "src");
        var separator = Path.DirectorySeparatorChar;

        Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".razor", StringComparison.Ordinal))
            .Where(f => !f.Contains($"{separator}obj{separator}", StringComparison.Ordinal) && !f.Contains($"{separator}bin{separator}", StringComparison.Ordinal))
            .Where(f => PageMinusOne().IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(source, f).Replace(separator, '/'))
            .ShouldBe(["Zebda.Application/Common/Paging/PagedResponse.cs"]);
    }

    [Theory]
    [InlineData(".Skip((query.Page - 1) * query.PageSize)")]
    [InlineData("var skip = (page - 1L) * pageSize;")]
    [InlineData("(currentPage-1)")]
    public void ThePattern_FindsTheUsualForms(string code) => PageMinusOne().IsMatch(code).ShouldBeTrue();

    [GeneratedRegex(@"page\s*-\s*1L?\b", RegexOptions.IgnoreCase)]
    private static partial Regex PageMinusOne();
}
