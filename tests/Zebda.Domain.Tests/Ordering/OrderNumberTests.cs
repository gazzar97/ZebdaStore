using Zebda.Domain.Ordering;

namespace Zebda.Domain.Tests.Ordering;

public class OrderNumberTests
{
    [Theory]
    [InlineData(260001L, "ZB-260001")]
    [InlineData(999999L, "ZB-999999")]
    [InlineData(1000000L, "ZB-1000000")]
    public void Format_PrefixesTheSequenceValue(long value, string expected) => OrderNumber.Format(value).ShouldBe(expected);

    [Fact]
    public void Format_RejectsNonPositive()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => OrderNumber.Format(0));
        Should.Throw<ArgumentOutOfRangeException>(() => OrderNumber.Format(-1));
    }

    [Fact]
    public void FirstValue_IsTheDocumentedStart() => OrderNumber.FirstSequenceValue.ShouldBe(260001L);

    [Theory]
    [InlineData("ZB-260001", "ZB-260001")]
    [InlineData("zb-2600", "ZB-2600")]
    [InlineData(" 260001 ", "ZB-260001")]
    [InlineData("٢٦٠٠٠١", "ZB-260001")]
    [InlineData("ZB-", null)]
    [InlineData("ZB-12a", null)]
    [InlineData("أحمد", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void SearchPrefix_ParsesOrderNumberSearches(string? input, string? expected) => OrderNumber.SearchPrefix(input).ShouldBe(expected);
}
