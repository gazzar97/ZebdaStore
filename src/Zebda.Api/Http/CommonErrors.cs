namespace Zebda.Api.Http;

/// <summary>Generic <c>common.*</c> error codes (docs/06 §1.1) with Arabic titles that are safe to show to users.</summary>
public static class CommonErrors
{
    public static readonly CommonError ValidationFailed =
        new("common.validation_failed", "البيانات المُرسلة غير صحيحة", StatusCodes.Status400BadRequest);

    public static readonly CommonError Unauthorized =
        new("common.unauthorized", "يجب تسجيل الدخول أولاً", StatusCodes.Status401Unauthorized);

    public static readonly CommonError Forbidden =
        new("common.forbidden", "ليس لديك صلاحية لتنفيذ هذا الإجراء", StatusCodes.Status403Forbidden);

    public static readonly CommonError NotFound =
        new("common.not_found", "العنصر المطلوب غير موجود", StatusCodes.Status404NotFound);

    public static readonly CommonError RateLimited =
        new("common.rate_limited", "عدد الطلبات كبير جداً، حاول مرة أخرى بعد قليل", StatusCodes.Status429TooManyRequests);

    public static readonly CommonError InternalError =
        new("common.internal_error", "حدث خطأ غير متوقع، حاول مرة أخرى لاحقاً", StatusCodes.Status500InternalServerError);

    public static readonly CommonError IdempotencyKeyMissing =
        new("common.idempotency_key_missing", "مفتاح منع تكرار الطلب مفقود أو غير صالح", StatusCodes.Status400BadRequest);

    public static readonly CommonError IdempotencyKeyReused =
        new("common.idempotency_key_reused", "تم استخدام مفتاح منع التكرار نفسه مع طلب مختلف", StatusCodes.Status422UnprocessableEntity);

    public static readonly CommonError IdempotencyInProgress =
        new("common.idempotency_in_progress", "الطلب نفسه ما زال قيد التنفيذ، حاول بعد قليل", StatusCodes.Status409Conflict);

    public static readonly CommonError PreconditionFailed =
        new("common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى", StatusCodes.Status412PreconditionFailed);

    public static readonly CommonError PreconditionRequired =
        new("common.precondition_required", "نسخة البيانات المطلوب تعديلها غير محددة", StatusCodes.Status428PreconditionRequired);

    /// <summary>Fallback for any other 4xx (405, 406, 413, 415, ...); the response keeps its own status code.</summary>
    public static readonly CommonError RequestRejected =
        new("common.request_rejected", "تعذّر تنفيذ الطلب بهذه الصيغة", StatusCodes.Status400BadRequest);

    /// <summary>The generic error used when a response with <paramref name="status"/> carries no specific code.</summary>
    public static CommonError? ForStatus(int status) => status switch
    {
        StatusCodes.Status400BadRequest => ValidationFailed,
        StatusCodes.Status401Unauthorized => Unauthorized,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => NotFound,
        StatusCodes.Status412PreconditionFailed => PreconditionFailed,
        StatusCodes.Status428PreconditionRequired => PreconditionRequired,
        StatusCodes.Status429TooManyRequests => RateLimited,
        >= StatusCodes.Status500InternalServerError => InternalError,
        >= StatusCodes.Status400BadRequest => RequestRejected,
        _ => null,
    };

    /// <summary>Problem Details result for a common error.</summary>
    public static IResult ToProblem(this CommonError error, string? detail = null)
    {
        ArgumentNullException.ThrowIfNull(error);

        return TypedResults.Problem(
            detail: detail,
            statusCode: error.Status,
            title: error.Title,
            extensions: new Dictionary<string, object?> { [ProblemDetailsSetup.CodeKey] = error.Code });
    }
}
