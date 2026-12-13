using Zebda.Domain.Common;

namespace Zebda.Domain.Pricing;

/// <summary>Pricing error codes of 06 §1.1 («Cart &amp; pricing error codes») with their Arabic titles.</summary>
public static class PricingErrors
{
    public const string ValidationFailedCode = "common.validation_failed";

    public const string ValidationFailedTitle = "البيانات المُرسلة غير صحيحة";

    public static readonly Error CodeTaken =
        Error.Conflict("pricing.code_taken", "كود الخصم مستخدم بالفعل");

    public static readonly Error StatusTransitionInvalid =
        Error.Conflict("pricing.status_transition_invalid", "لا يمكن تغيير الحالة بهذا الشكل");

    public static readonly Error NotEditable =
        Error.Conflict("pricing.not_editable", "لا يمكن تعديل عنصر منتهي");

    /// <summary>Generic <c>common.not_found</c>.</summary>
    public static readonly Error NotFound =
        Error.NotFound("common.not_found", "العنصر المطلوب غير موجود");

    /// <summary>Generic <c>common.precondition_failed</c> (stale <c>If-Match</c>).</summary>
    public static readonly Error PreconditionFailed =
        Error.PreconditionFailed("common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى");

    /// <summary>The pricing rows of the 06 §1.1 table, in table order.</summary>
    public static IReadOnlyList<Error> All { get; } = [CodeTaken, StatusTransitionInvalid, NotEditable];

    /// <summary><c>common.validation_failed</c> with one or more field errors (camelCase paths).</summary>
    public static Error Fields(IReadOnlyList<FieldError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return new Error(ValidationFailedCode, ValidationFailedTitle, ErrorType.Validation)
        {
            FieldErrors = errors
                .GroupBy(e => e.Field, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray(), StringComparer.Ordinal),
        };
    }
}

/// <summary>One failed field rule (camelCase path + Arabic message).</summary>
public sealed record FieldError(string Field, string Message);
