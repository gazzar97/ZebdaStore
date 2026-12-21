using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>Identity error codes of docs/06 §1.1 with their Arabic titles and HTTP categories.</summary>
public static class IdentityErrors
{
    public const string ValidationFailedCode = "common.validation_failed";

    public const string ValidationFailedTitle = "البيانات المُرسلة غير صحيحة";

    public static readonly Error OtpInvalid =
        Error.Unprocessable("auth.otp_invalid", "رمز التحقق غير صحيح");

    public static readonly Error OtpExpired =
        Error.Unprocessable("auth.otp_expired", "انتهت صلاحية رمز التحقق، اطلب رمزاً جديداً");

    public static readonly Error OtpTooManyAttempts =
        Error.Unprocessable("auth.otp_too_many_attempts", "تجاوزت عدد المحاولات المسموح بها، اطلب رمزاً جديداً");

    public static readonly Error RefreshInvalid =
        Error.Unauthorized("auth.refresh_invalid", "انتهت الجلسة، سجّل الدخول مرة أخرى");

    public static readonly Error CustomerBlocked =
        Error.Forbidden("customer.blocked", "تم إيقاف حسابك، تواصل مع خدمة العملاء");

    /// <summary>Admin block of a customer who is not <c>Active</c>, or unblock of a <c>PendingDeletion</c>/<c>Deleted</c> one (06 §1.1).</summary>
    public static readonly Error StatusTransitionInvalid =
        Error.Conflict("customer.status_transition_invalid", "لا يمكن تغيير حالة هذا العميل");

    public static readonly Error ProfileIncomplete =
        Error.Forbidden("profile.incomplete", "أكمل بياناتك أولاً");

    public static readonly Error DeletionBlocked =
        Error.Conflict("profile.deletion_blocked", "لا يمكن حذف الحساب الآن لوجود طلب جارٍ أو طلب جماعي مفتوح");

    public static readonly Error AddressLimitReached =
        Error.Conflict("address.limit_reached", "وصلت للحد الأقصى لعدد العناوين");

    public static readonly Error InvalidCredentials =
        Error.Unauthorized("auth.invalid_credentials", "رقم الموبايل أو كلمة المرور غير صحيحة");

    public static readonly Error CurrentPasswordInvalid =
        Error.Unprocessable("auth.current_password_invalid", "كلمة المرور الحالية غير صحيحة");

    public static readonly Error CurrentPasswordRequired =
        Error.Unprocessable("auth.current_password_required", "أدخل كلمة المرور الحالية، أو سجّل الدخول برمز التحقق مرة أخرى");

    public static readonly Error AdminInvalidCredentials =
        Error.Unauthorized("admin.invalid_credentials", "البريد الإلكتروني أو كلمة المرور غير صحيحة");

    public static readonly Error AdminPasswordChangeRequired =
        Error.Forbidden("admin.password_change_required", "يجب تغيير كلمة المرور أولاً");

    public static readonly Error AdminCurrentPasswordInvalid =
        Error.Unprocessable("admin.current_password_invalid", "كلمة المرور الحالية غير صحيحة");

    public static readonly Error AdminEmailTaken =
        Error.Conflict("admin.email_taken", "البريد الإلكتروني مستخدم بالفعل");

    public static readonly Error RoleNameTaken =
        Error.Conflict("admin.role_name_taken", "اسم الدور مستخدم بالفعل");

    public static readonly Error RoleLocked =
        Error.Conflict("admin.role_locked", "لا يمكن تعديل هذا الدور أو حذفه");

    public static readonly Error RoleInUse =
        Error.Conflict("admin.role_in_use", "لا يمكن حذف دور مرتبط بمستخدمين");

    public static readonly Error LastAdminManager =
        Error.Conflict("admin.last_admin_manager", "يجب أن يبقى مستخدم نشط واحد على الأقل بصلاحية إدارة المستخدمين");

    /// <summary>Generic <c>common.not_found</c> (used to hide other customers' resources too).</summary>
    public static readonly Error NotFound =
        Error.NotFound("common.not_found", "العنصر المطلوب غير موجود");

    /// <summary>Generic <c>common.precondition_failed</c> (stale or malformed <c>If-Match</c>).</summary>
    public static readonly Error PreconditionFailed =
        Error.PreconditionFailed("common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى");

    public const string RateLimitedCode = "auth.rate_limited";

    public const string RateLimitedTitle = "طلبت رموزاً كثيرة، حاول مرة أخرى بعد قليل";

    public const string LockedOutCode = "admin.locked_out";

    public const string LockedOutTitle = "تم إيقاف تسجيل الدخول مؤقتاً بسبب محاولات خاطئة متكررة";

    public const string CustomerLockedOutCode = "auth.locked_out";

    public const string CustomerLockedOutTitle = "تم إيقاف الدخول بكلمة المرور مؤقتاً بسبب محاولات خاطئة متكررة، حاول بعد قليل أو استخدم «نسيت كلمة المرور»";

    /// <summary><c>auth.locked_out</c> (429) with the remaining customer password lockout (D-055).</summary>
    public static Error CustomerLockedOut(TimeSpan retryAfter) =>
        Error.TooManyRequests(CustomerLockedOutCode, CustomerLockedOutTitle, retryAfter);

    /// <summary><c>auth.rate_limited</c> (429) with the time until the next OTP may be requested.</summary>
    public static Error OtpRateLimited(TimeSpan retryAfter) =>
        Error.TooManyRequests(RateLimitedCode, RateLimitedTitle, retryAfter);

    /// <summary><c>admin.locked_out</c> (429) with the remaining lockout.</summary>
    public static Error AdminLockedOut(TimeSpan retryAfter) =>
        Error.TooManyRequests(LockedOutCode, LockedOutTitle, retryAfter);

    /// <summary><c>common.validation_failed</c> for one field.</summary>
    public static Error Field(string field, string message) =>
        Error.ValidationField(ValidationFailedCode, ValidationFailedTitle, field, message);
}
