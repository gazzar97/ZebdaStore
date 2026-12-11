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
    /// <summary>Parses the Problem Details body of a failed call; <c>false</c> when the body isn't one.</summary>
    public static bool TryGetProblem(this ZebdaApiException exception, out ApiProblem problem)
    {
        ArgumentNullException.ThrowIfNull(exception);

        problem = null!;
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
}
