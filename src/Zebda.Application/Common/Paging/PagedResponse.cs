namespace Zebda.Application.Common.Paging;

/// <summary>A page of results (docs/06 §1 Pagination).</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public static class Paging
{
    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;

    /// <summary>
    /// How many rows to skip for <paramref name="page"/>, or <c>null</c> when it starts after the last row: the list is then empty, without
    /// a page query. There is no upper limit for <paramref name="page"/>, so the product needs <c>long</c>.
    /// </summary>
    public static int? OffsetOf(int page, int pageSize, int total)
    {
        var offset = (page - 1L) * pageSize;
        return offset >= total ? null : (int)offset;
    }
}
