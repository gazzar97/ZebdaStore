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

    /// <summary>
    /// Optional extra Problem Details members (camelCase name → value), rendered at the top level of the response,
    /// e.g. the fresh <c>quote</c> of a failed checkout (06 §1.1, codes marked <b>Q</b>). Never contains secrets or PII.
    /// </summary>
    public IReadOnlyDictionary<string, object?>? Extensions { get; init; }

    /// <summary>A copy of this error carrying one extra Problem Details member.</summary>
    public Error WithExtension(string name, object? value)
    {
        var extensions = Extensions is null
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            : new Dictionary<string, object?>(Extensions, StringComparer.Ordinal);
        extensions[name] = value;
        return this with { Extensions = extensions };
    }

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
