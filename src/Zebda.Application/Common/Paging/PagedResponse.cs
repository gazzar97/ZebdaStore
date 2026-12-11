namespace Zebda.Application.Common.Paging;

/// <summary>A page of results (docs/06 §1 Pagination).</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public static class Paging
{
    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;
}
