using System.Net;
using System.Reflection;
using Zebda.Api.Http;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 25: every identity/common error renders as Problem Details with the code, status and title of docs/06 §1.1.</summary>
[Collection(ApiCollection.Name)]
public class IdentityProblemDetailsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>docs/06 §1.1, copied verbatim: (member, code, status, title).</summary>
    public static TheoryData<string, string, int, string> IdentityTable => new()
    {
        { nameof(IdentityErrors.OtpInvalid), "auth.otp_invalid", 422, "رمز التحقق غير صحيح" },
        { nameof(IdentityErrors.OtpExpired), "auth.otp_expired", 422, "انتهت صلاحية رمز التحقق، اطلب رمزاً جديداً" },
        { nameof(IdentityErrors.OtpTooManyAttempts), "auth.otp_too_many_attempts", 422, "تجاوزت عدد المحاولات المسموح بها، اطلب رمزاً جديداً" },
        { nameof(IdentityErrors.OtpRateLimited), "auth.rate_limited", 429, "طلبت رموزاً كثيرة، حاول مرة أخرى بعد قليل" },
        { nameof(IdentityErrors.RefreshInvalid), "auth.refresh_invalid", 401, "انتهت الجلسة، سجّل الدخول مرة أخرى" },
        { nameof(IdentityErrors.CustomerBlocked), "customer.blocked", 403, "تم إيقاف حسابك، تواصل مع خدمة العملاء" },
        { nameof(IdentityErrors.StatusTransitionInvalid), "customer.status_transition_invalid", 409, "لا يمكن تغيير حالة هذا العميل" },
        { nameof(IdentityErrors.ProfileIncomplete), "profile.incomplete", 403, "أكمل بياناتك أولاً" },
        { nameof(IdentityErrors.DeletionBlocked), "profile.deletion_blocked", 409, "لا يمكن حذف الحساب الآن لوجود طلب جارٍ أو طلب جماعي مفتوح" },
        { nameof(IdentityErrors.AddressLimitReached), "address.limit_reached", 409, "وصلت للحد الأقصى لعدد العناوين" },
        { nameof(IdentityErrors.InvalidCredentials), "auth.invalid_credentials", 401, "رقم الموبايل أو كلمة المرور غير صحيحة" },
        { nameof(IdentityErrors.CustomerLockedOut), "auth.locked_out", 429, "تم إيقاف الدخول بكلمة المرور مؤقتاً بسبب محاولات خاطئة متكررة، حاول بعد قليل أو استخدم «نسيت كلمة المرور»" },
        { nameof(IdentityErrors.CurrentPasswordInvalid), "auth.current_password_invalid", 422, "كلمة المرور الحالية غير صحيحة" },
        { nameof(IdentityErrors.CurrentPasswordRequired), "auth.current_password_required", 422, "أدخل كلمة المرور الحالية، أو سجّل الدخول برمز التحقق مرة أخرى" },
        { nameof(IdentityErrors.AdminInvalidCredentials), "admin.invalid_credentials", 401, "البريد الإلكتروني أو كلمة المرور غير صحيحة" },
        { nameof(IdentityErrors.AdminLockedOut), "admin.locked_out", 429, "تم إيقاف تسجيل الدخول مؤقتاً بسبب محاولات خاطئة متكررة" },
        { nameof(IdentityErrors.AdminPasswordChangeRequired), "admin.password_change_required", 403, "يجب تغيير كلمة المرور أولاً" },
        { nameof(IdentityErrors.AdminCurrentPasswordInvalid), "admin.current_password_invalid", 422, "كلمة المرور الحالية غير صحيحة" },
        { nameof(IdentityErrors.AdminEmailTaken), "admin.email_taken", 409, "البريد الإلكتروني مستخدم بالفعل" },
        { nameof(IdentityErrors.RoleNameTaken), "admin.role_name_taken", 409, "اسم الدور مستخدم بالفعل" },
        { nameof(IdentityErrors.RoleLocked), "admin.role_locked", 409, "لا يمكن تعديل هذا الدور أو حذفه" },
        { nameof(IdentityErrors.RoleInUse), "admin.role_in_use", 409, "لا يمكن حذف دور مرتبط بمستخدمين" },
        { nameof(IdentityErrors.LastAdminManager), "admin.last_admin_manager", 409, "يجب أن يبقى مستخدم نشط واحد على الأقل بصلاحية إدارة المستخدمين" },
        { nameof(IdentityErrors.NotFound), "common.not_found", 404, "العنصر المطلوب غير موجود" },
        { nameof(IdentityErrors.PreconditionFailed), "common.precondition_failed", 412, "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى" },
    };

    public static TheoryData<string, string, int, string> CommonTable => new()
    {
        { nameof(CommonErrors.ValidationFailed), "common.validation_failed", 400, "البيانات المُرسلة غير صحيحة" },
        { nameof(CommonErrors.Unauthorized), "common.unauthorized", 401, "يجب تسجيل الدخول أولاً" },
        { nameof(CommonErrors.Forbidden), "common.forbidden", 403, "ليس لديك صلاحية لتنفيذ هذا الإجراء" },
        { nameof(CommonErrors.NotFound), "common.not_found", 404, "العنصر المطلوب غير موجود" },
        { nameof(CommonErrors.RateLimited), "common.rate_limited", 429, "عدد الطلبات كبير جداً، حاول مرة أخرى بعد قليل" },
        { nameof(CommonErrors.IdempotencyKeyMissing), "common.idempotency_key_missing", 400, "مفتاح منع تكرار الطلب مفقود أو غير صالح" },
        { nameof(CommonErrors.IdempotencyKeyReused), "common.idempotency_key_reused", 422, "تم استخدام مفتاح منع التكرار نفسه مع طلب مختلف" },
        { nameof(CommonErrors.IdempotencyInProgress), "common.idempotency_in_progress", 409, "الطلب نفسه ما زال قيد التنفيذ، حاول بعد قليل" },
        { nameof(CommonErrors.PreconditionFailed), "common.precondition_failed", 412, "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى" },
        { nameof(CommonErrors.PreconditionRequired), "common.precondition_required", 428, "نسخة البيانات المطلوب تعديلها غير محددة" },
        { nameof(CommonErrors.RequestRejected), "common.request_rejected", 400, "تعذّر تنفيذ الطلب بهذه الصيغة" },
        { nameof(CommonErrors.InternalError), "common.internal_error", 500, "حدث خطأ غير متوقع، حاول مرة أخرى لاحقاً" },
    };

    [Theory]
    [MemberData(nameof(IdentityTable))]
    public async Task IdentityError_RendersTheDocumentedProblem(string member, string code, int status, string title)
    {
        var response = await factory.CreateClient().GetAsync($"/api/v1/test/identity-errors/{member}", Ct);

        var body = await response.ShouldBeProblemAsync((HttpStatusCode)status, code);
        body.GetProperty("title").GetString().ShouldBe(title);
        if (status == 429)
        {
            response.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBe(member == nameof(IdentityErrors.OtpRateLimited) ? 43 : 840);
        }
    }

    [Theory]
    [MemberData(nameof(CommonTable))]
    public async Task CommonError_RendersTheDocumentedProblem(string member, string code, int status, string title)
    {
        var response = await factory.CreateClient().GetAsync($"/api/v1/test/common-errors/{member}", Ct);

        response.StatusCode.ShouldBe((HttpStatusCode)status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var body = await response.JsonAsync();
        body.GetProperty("code").GetString().ShouldBe(code);
        body.GetProperty("title").GetString().ShouldBe(title);
    }

    [Fact]
    public void EveryIdentityErrorMember_IsCoveredByTheDocumentedTable()
    {
        var documented = IdentityTable.Select(row => row.Data.Item1).ToHashSet();
        var members = typeof(IdentityErrors).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(Error)).Select(f => f.Name)
            .Concat(typeof(IdentityErrors).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.ReturnType == typeof(Error) && m.Name != nameof(IdentityErrors.Field)).Select(m => m.Name));

        members.ShouldAllBe(m => documented.Contains(m));
        typeof(CommonErrors).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(CommonError))
            .Select(f => f.Name).ShouldBe(CommonTable.Select(row => row.Data.Item1), ignoreOrder: true);
    }
}
