using FluentValidation;
using Zebda.Application.Catalog.Browse;
using Zebda.Application.Common.Validation;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Application.Catalog.Admin;

public sealed class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(r => r.Name)
            .Must(name => Category.NormalizeName(name).Length is >= Category.MinNameLength and <= Category.MaxNameLength)
            .WithMessage($"اسم القسم يجب أن يكون بين {Category.MinNameLength} و{Category.MaxNameLength} حرفاً");
        RuleFor(r => r.Slug)
            .Must(slug => Category.NormalizeSlug(slug) is not { } value || Category.IsValidSlug(value))
            .WithMessage("الرابط المختصر يجب أن يتكون من حروف إنجليزية صغيرة وأرقام وشرطات (2–60 حرفاً)");
    }
}

public sealed class ReorderCategoriesRequestValidator : AbstractValidator<ReorderCategoriesRequest>
{
    public ReorderCategoriesRequestValidator()
    {
        RuleFor(r => r.CategoryIds)
            .NotNull().WithMessage("الأقسام مطلوبة")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithMessage("القسم مكرر في الترتيب");
    }
}

public sealed class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(r => r.Name)
            .Must(name => Product.NormalizeName(name).Length is >= Product.MinNameLength and <= Product.MaxNameLength)
            .WithMessage($"اسم المنتج يجب أن يكون بين {Product.MinNameLength} و{Product.MaxNameLength} حرفاً");
        RuleFor(r => r.Description)
            .Must(d => Product.NormalizeDescription(d) is not { } value || value.Length <= Product.MaxDescriptionLength)
            .WithMessage($"الوصف يجب ألا يزيد عن {Product.MaxDescriptionLength} حرف");
        RuleFor(r => r.CategoryId).NotEmpty().WithMessage("القسم مطلوب");
    }
}

public sealed class SetProductImagesRequestValidator : AbstractValidator<SetProductImagesRequest>
{
    public SetProductImagesRequestValidator()
    {
        RuleFor(r => r.ImageIds)
            .NotNull().WithMessage("الصور مطلوبة")
            .Must(ids => ids is null || ids.Count <= Product.MaxImages).WithMessage($"يمكن إضافة {Product.MaxImages} صور على الأكثر")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithMessage("الصورة مكررة");
    }
}

public sealed class CreateVariantRequestValidator : AbstractValidator<CreateVariantRequest>
{
    public CreateVariantRequestValidator()
    {
        VariantRules.Name(this, r => r.Name);
        VariantRules.Sku(this, r => r.Sku);
        VariantRules.LowStock(this, r => r.LowStockThreshold);
        VariantRules.MaxPerOrder(this, r => r.MaxPerOrder);
        RuleFor(r => r).Custom((r, context) => VariantRules.Pricing(context, r.Price, r.SalePrice, r.SaleStartsAt, r.SaleEndsAt));
    }
}

public sealed class UpdateVariantRequestValidator : AbstractValidator<UpdateVariantRequest>
{
    public UpdateVariantRequestValidator()
    {
        VariantRules.Name(this, r => r.Name);
        VariantRules.Sku(this, r => r.Sku);
        VariantRules.LowStock(this, r => r.LowStockThreshold);
        VariantRules.MaxPerOrder(this, r => r.MaxPerOrder);
        RuleFor(r => r.SortOrder).GreaterThanOrEqualTo(0).WithMessage("الترتيب يجب ألا يكون سالباً");
    }
}

public sealed class SetVariantPriceRequestValidator : AbstractValidator<SetVariantPriceRequest>
{
    public SetVariantPriceRequestValidator()
    {
        RuleFor(r => r).Custom((r, context) => VariantRules.Pricing(context, r.Price, r.SalePrice, r.SaleStartsAt, r.SaleEndsAt));
    }
}

public sealed class StockAdjustmentRequestValidator : AbstractValidator<StockAdjustmentRequest>
{
    public StockAdjustmentRequestValidator()
    {
        RuleFor(r => r).Custom((r, context) => VariantRules.AddFieldErrors(context, StockAdjustmentRules.Validate(r.Delta, r.Reason, r.Note)));
    }
}

public sealed class AdminListProductsQueryValidator : AbstractValidator<AdminListProductsQuery>
{
    public AdminListProductsQueryValidator()
    {
        RuleFor(q => q.Q!)
            .MaximumLength(ListProductsQueryValidator.MaxQueryLength).WithMessage($"نص البحث يجب ألا يزيد عن {ListProductsQueryValidator.MaxQueryLength} حرف")
            .StorableText()
            .When(q => q.Q is not null);
        RuleFor(q => q.Stock)
            .Must(s => StockFilters.TryParse(s, out _))
            .WithMessage("حالة المخزون يجب أن تكون \"منخفض\" أو \"نفد\"");
        CatalogPaging.AddRules(this, q => q.Page, q => q.PageSize);
    }
}

public sealed class ListStockMovementsQueryValidator : AbstractValidator<ListStockMovementsQuery>
{
    public ListStockMovementsQueryValidator()
    {
        CatalogPaging.AddRules(this, q => q.Page, q => q.PageSize);
    }
}

internal static class VariantRules
{
    public static void Name<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, string>> name) =>
        validator.RuleFor(name)
            .Must(n => n is not null && n.Trim().Length is >= 1 and <= ProductVariant.MaxNameLength)
            .WithMessage($"اسم العبوة يجب أن يكون بين 1 و{ProductVariant.MaxNameLength} حرفاً");

    public static void Sku<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, string>> sku) =>
        validator.RuleFor(sku)
            .Must(Domain.Catalog.Sku.IsValid)
            .WithMessage($"رمز SKU يجب أن يكون من 1 إلى {Domain.Catalog.Sku.MaxLength} حرفاً من الحروف الإنجليزية والأرقام و . _ -");

    public static void LowStock<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, int>> threshold) =>
        validator.RuleFor(threshold)
            .InclusiveBetween(0, ProductVariant.MaxLowStockThreshold)
            .WithMessage($"حد المخزون المنخفض يجب أن يكون بين 0 و{ProductVariant.MaxLowStockThreshold}");

    public static void MaxPerOrder<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, int?>> maxPerOrder) =>
        validator.RuleFor(maxPerOrder)
            .Must(m => m is null or >= 1 and <= ProductVariant.MaxPerOrderLimit)
            .WithMessage($"الحد الأقصى للطلب يجب أن يكون بين 1 و{ProductVariant.MaxPerOrderLimit}");

    public static void Pricing<T>(ValidationContext<T> context, long price, long? salePrice, DateTimeOffset? startsAt, DateTimeOffset? endsAt) =>
        AddFieldErrors(context, PriceRules.Validate(price, salePrice, startsAt, endsAt));

    /// <summary>Adds a domain field error as failures with its camelCase property names.</summary>
    public static void AddFieldErrors<T>(ValidationContext<T> context, Error? error)
    {
        if (error?.FieldErrors is not { } fields)
        {
            return;
        }

        foreach (var (field, messages) in fields)
        {
            foreach (var message in messages)
            {
                context.AddFailure(field, message);
            }
        }
    }
}
