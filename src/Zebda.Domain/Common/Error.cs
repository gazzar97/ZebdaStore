namespace Zebda.Domain.Common;

/// <summary>
/// A domain error with a stable <paramref name="Code"/> (e.g. <c>cart.item_out_of_stock</c>) and an
/// Arabic <paramref name="Title"/> that is safe to show to end users.
/// </summary>
public sealed record Error(string Code, string Title, ErrorType Type, string? Detail = null)
{
    public static Error Validation(string code, string title, string? detail = null) =>
        new(code, title, ErrorType.Validation, detail);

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
}
