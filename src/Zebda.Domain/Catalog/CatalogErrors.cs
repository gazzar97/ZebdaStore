using Zebda.Domain.Common;

namespace Zebda.Domain.Catalog;

/// <summary>Catalog error codes of docs/06 §1.1 with their Arabic titles and HTTP categories.</summary>
public static class CatalogErrors
{
    public const string ValidationFailedCode = "common.validation_failed";

    public const string ValidationFailedTitle = "البيانات المُرسلة غير صحيحة";

    public static readonly Error CategoryInvalidParent =
        Error.Conflict("catalog.category_invalid_parent", "لا يمكن وضع القسم تحت هذا القسم");

    public static readonly Error CategoryNameTaken =
        Error.Conflict("catalog.category_name_taken", "يوجد قسم بنفس الاسم في هذا المستوى");

    public static readonly Error SlugTaken =
        Error.Conflict("catalog.slug_taken", "الرابط المختصر مستخدم بالفعل");

    public static readonly Error SkuTaken =
        Error.Conflict("catalog.sku_taken", "رمز SKU مستخدم بالفعل");

    public static readonly Error ProductNotActivatable =
        Error.Conflict("catalog.product_not_activatable", "لا يمكن تفعيل المنتج قبل إضافة عبوة مفعّلة");

    public static readonly Error StockNegative =
        Error.Conflict("catalog.stock_negative", "الكمية في المخزون لا تكفي لهذا التعديل");

    public static readonly Error ImageInvalid =
        Error.Validation("image.invalid", "الصورة غير صالحة، استخدم صورة JPEG أو PNG أو WebP");

    public static readonly Error ImageTooLarge =
        Error.PayloadTooLarge("image.too_large", "حجم الصورة أكبر من 5 ميجابايت");

    public static readonly Error ImageDimensionsInvalid =
        Error.Validation("image.dimensions_invalid", "أبعاد الصورة غير مناسبة، يجب أن يكون كل بُعد بين 100 و8000 بكسل");

    /// <summary>Generic <c>common.not_found</c> (unknown or invisible catalog resource).</summary>
    public static readonly Error NotFound =
        Error.NotFound("common.not_found", "العنصر المطلوب غير موجود");

    /// <summary>Generic <c>common.precondition_failed</c> (stale <c>If-Match</c>).</summary>
    public static readonly Error PreconditionFailed =
        Error.PreconditionFailed("common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى");

    /// <summary>Generic <c>common.idempotency_key_reused</c>: another stock adjustment was applied with this key.</summary>
    public static readonly Error IdempotencyKeyReused =
        Error.Unprocessable("common.idempotency_key_reused", "تم استخدام مفتاح منع التكرار نفسه مع طلب مختلف");

    /// <summary>The Catalog error codes table of docs/06 §1.1, in table order.</summary>
    public static IReadOnlyList<Error> All { get; } =
    [
        CategoryInvalidParent, CategoryNameTaken, SlugTaken, SkuTaken, ProductNotActivatable, StockNegative,
        ImageInvalid, ImageTooLarge, ImageDimensionsInvalid,
    ];

    /// <summary><c>common.validation_failed</c> for one field (camelCase path).</summary>
    public static Error Field(string field, string message) =>
        Error.ValidationField(ValidationFailedCode, ValidationFailedTitle, field, message);
}
