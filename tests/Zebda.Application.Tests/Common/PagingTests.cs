using Zebda.Application.Common.Paging;

namespace Zebda.Application.Tests.Common;

/// <summary>P5 B1b, AC 7.</summary>
public class PagingTests
{
    [Theory]
    [InlineData(1, 20, 45, 0)]
    [InlineData(2, 20, 40, 20)] // the last page, full
    [InlineData(3, 20, 40, null)] // exactly at the total
    [InlineData(3, 20, 41, 40)] // one row past a page border
    [InlineData(1, 20, 0, null)]
    [InlineData(21_474_838, 100, 5, null)]
    [InlineData(42_949_674, 100, 5, null)]
    [InlineData(int.MaxValue, 100, int.MaxValue, null)]
    [InlineData(int.MaxValue, 1, int.MaxValue, int.MaxValue - 1)]
    [InlineData(21_474_837, 100, int.MaxValue, 2_147_483_600)]
    public void OffsetOf_IsNullAfterTheLastRow(int page, int pageSize, int total, int? expected) =>
        Paging.OffsetOf(page, pageSize, total).ShouldBe(expected);
}
