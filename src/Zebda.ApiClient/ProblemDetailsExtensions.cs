using System.Text.Json;

namespace Zebda.ApiClient;

/// <summary>The parts of an RFC 9457 Problem Details response the UIs use (docs/06 §1.1).</summary>
/// <param name="Code">Stable error code, e.g. <c>admin.locked_out</c>.</param>
/// <param name="Title">Arabic title, safe to show.</param>
/// <param name="Status">HTTP status.</param>
/// <param name="Errors">Field errors (camelCase keys) for <c>common.validation_failed</c>.</param>
public sealed record ApiProblem(string Code, string Title, int Status, IReadOnlyDictionary<string, string[]> Errors);

public static class ProblemDetailsExtensions
{
    /// <summary>
    /// Reads the Problem Details of a failed call; <c>false</c> when there are none. For the documented error statuses the client has
    /// already parsed the body and leaves <see cref="ZebdaApiException.Response"/> empty; for other statuses only that text exists.
    /// </summary>
    public static bool TryGetProblem(this ZebdaApiException exception, out ApiProblem problem)
    {
        ArgumentNullException.ThrowIfNull(exception);

        problem = null!;
        switch (exception)
        {
            case ZebdaApiException<HttpValidationProblemDetails> { Result: { Code: { } typedCode, Title: { } typedTitle } typed }:
                problem = new ApiProblem(typedCode, typedTitle, typed.Status ?? exception.StatusCode, ToErrors(typed.Errors));
                return true;
            case ZebdaApiException<ProblemDetails> { Result: { Code: { } typedCode, Title: { } typedTitle } typed }:
                problem = new ApiProblem(typedCode, typedTitle, typed.Status ?? exception.StatusCode, ToErrors(null));
                return true;
            case ZebdaApiException<CheckoutProblem> { Result: { Code: { } typedCode, Title: { } typedTitle } typed }:
                problem = new ApiProblem(typedCode, typedTitle, typed.Status ?? exception.StatusCode, ToErrors(null));
                return true;
            case ZebdaApiException<GroupProblem> { Result: { Code: { } typedCode, Title: { } typedTitle } typed }:
                problem = new ApiProblem(typedCode, typedTitle, typed.Status ?? exception.StatusCode, ToErrors(null));
                return true;
        }

        if (string.IsNullOrWhiteSpace(exception.Response))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(exception.Response);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("code", out var code) || code.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("title", out var title) || title.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var status = root.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetInt32() : exception.StatusCode;
            var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
            if (root.TryGetProperty("errors", out var e) && e.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in e.EnumerateObject())
                {
                    errors[field.Name] = field.Value.ValueKind == JsonValueKind.Array
                        ? field.Value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!).ToArray()
                        : [];
                }
            }

            problem = new ApiProblem(code.GetString()!, title.GetString()!, status, errors);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static Dictionary<string, string[]> ToErrors(IDictionary<string, ICollection<string>>? errors) =>
        errors?.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal) ?? [];
}
