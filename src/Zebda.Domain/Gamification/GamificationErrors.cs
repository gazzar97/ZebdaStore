using Zebda.Domain.Common;

namespace Zebda.Domain.Gamification;

/// <summary>Gamification error codes of 06 §1.1 («Group, campaign and rewards error codes») with their Arabic titles.</summary>
public static class GamificationErrors
{
    public const string ValidationFailedCode = "common.validation_failed";

    public const string ValidationFailedTitle = "البيانات المُرسلة غير صحيحة";

    public static readonly Error CampaignNotEditable =
        Error.Conflict("campaign.not_editable", "لا يمكن تعديل هذه البيانات في حالة الحملة الحالية");

    public static readonly Error CampaignStatusTransitionInvalid =
        Error.Conflict("campaign.status_transition_invalid", "لا يمكن تغيير حالة الحملة بهذا الشكل");

    public static readonly Error CampaignWindowEnded =
        Error.Conflict("campaign.window_ended", "تاريخ نهاية الحملة فات، عدّل التاريخ الأول");

    /// <summary>Generic <c>common.not_found</c>.</summary>
    public static readonly Error NotFound =
        Error.NotFound("common.not_found", "العنصر المطلوب غير موجود");

    /// <summary>Generic <c>common.precondition_failed</c> (stale <c>If-Match</c>).</summary>
    public static readonly Error PreconditionFailed =
        Error.PreconditionFailed("common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى");

    /// <summary><c>common.validation_failed</c> with one or more field errors (camelCase paths).</summary>
    public static Error Fields(IReadOnlyList<FieldError> errors) =>
        new(ValidationFailedCode, ValidationFailedTitle, ErrorType.Validation) { FieldErrors = ToDictionary(errors) };

    /// <summary>The <c>errors</c> member of a validation problem: messages by field path.</summary>
    public static IReadOnlyDictionary<string, string[]> ToDictionary(IReadOnlyList<FieldError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return errors
            .GroupBy(e => e.Field, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray(), StringComparer.Ordinal);
    }
}
