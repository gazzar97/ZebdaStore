using FluentValidation;
using Zebda.Application.Common.Paging;
using Zebda.Application.Common.Validation;

namespace Zebda.Application.Catalog.Browse;

public sealed class ListProductsQueryValidator : AbstractValidator<ListProductsQuery>
{
    public const int MaxQueryLength = 100;

    public ListProductsQueryValidator()
    {
        RuleFor(q => q.Q!)
            .MaximumLength(MaxQueryLength).WithMessage($"نص البحث يجب ألا يزيد عن {MaxQueryLength} حرف")
            .StorableText()
            .When(q => q.Q is not null);
        RuleFor(q => q.Sort)
            .Must(sort => ProductSorts.TryParse(sort, out _))
            .When(q => q.Sort is not null)
            .WithMessage("الترتيب غير صحيح");
        CatalogPaging.AddRules(this, q => q.Page, q => q.PageSize);
    }
}

internal static class CatalogPaging
{
    public static void AddRules<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, int>> page, System.Linq.Expressions.Expression<Func<T, int>> pageSize)
    {
        validator.RuleFor(page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        validator.RuleFor(pageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
    }
}
