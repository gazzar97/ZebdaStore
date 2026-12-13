using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>Inline field errors from a Problem <c>errors</c> map (camelCase keys, prefix match for nested keys).</summary>
public sealed class FieldErrors(IReadOnlyDictionary<string, string[]> errors)
{
    public static FieldErrors None { get; } = new(new Dictionary<string, string[]>());

    public static FieldErrors From(ApiProblem? problem) => problem?.Errors is { Count: > 0 } errors ? new(errors) : None;

    public static FieldErrors Single(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });

    public bool Any => errors.Count > 0;

    public bool Has(string field) => errors.Keys.Any(k => Matches(k, field));

    public string? Of(string field)
    {
        var messages = errors.Where(e => Matches(e.Key, field)).SelectMany(e => e.Value).ToList();
        return messages.Count == 0 ? null : string.Join(" ", messages);
    }

    private static bool Matches(string key, string field) =>
        key.Equals(field, StringComparison.OrdinalIgnoreCase)
        || key.StartsWith(field + "[", StringComparison.OrdinalIgnoreCase)
        || key.StartsWith(field + ".", StringComparison.OrdinalIgnoreCase);
}
