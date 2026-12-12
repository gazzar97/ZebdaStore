namespace Zebda.Domain.Common;

/// <summary>
/// A domain error with a stable <paramref name="Code"/> (e.g. <c>cart.item_out_of_stock</c>) and an
/// Arabic <paramref name="Title"/> that is safe to show to end users.
/// </summary>
/// <param name="RetryAfter">Only with <see cref="ErrorType.TooManyRequests"/>: how long the client must wait.</param>
public sealed record Error(string Code, string Title, ErrorType Type, string? Detail = null, TimeSpan? RetryAfter = null)
{
    /// <summary>
    /// Optional field errors (camelCase property path → messages) for <see cref="ErrorType.Validation"/> errors raised
    /// by handlers (e.g. an unknown role id); rendered as the Problem Details <c>errors</c> member.
    /// </summary>
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    public static Error Validation(string code, string title, string? detail = null) =>
        new(code, title, ErrorType.Validation, detail);

    /// <summary>A validation error for one field (<paramref name="field"/> is the camelCase property path).</summary>
    public static Error ValidationField(string code, string title, string field, string message) =>
        new(code, title, ErrorType.Validation)
        {
            FieldErrors = new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] },
        };

    public static Error Unauthorized(string code, string title, string? detail = null) =>
        new(code, title, ErrorType.Unauthorized, detail);

    public static Error Forbidden(string code, string title, string? detail = null) =>
        new(code, title, ErrorType.Forbidden, detail);

    public static Error NotFound(string code, string title, string? detail = null) =>
        new(code, title, ErrorType.NotFound, detail);

    public static Error Conflict(string code, string title, string? detail = null) =>
        new(code, title, ErrorType.Conflict, detail);

    public static Error Unprocessable(string code, string title, string? detail = null) =>
        new(code, title, ErrorType.Unprocessable, detail);

    public static Error TooManyRequests(string code, string title, TimeSpan retryAfter) =>
        new(code, title, ErrorType.TooManyRequests, RetryAfter: retryAfter);

    public static Error PreconditionFailed(string code, string title) =>
        new(code, title, ErrorType.PreconditionFailed);

    public static Error PayloadTooLarge(string code, string title) =>
        new(code, title, ErrorType.PayloadTooLarge);
}
