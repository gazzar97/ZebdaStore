using FluentValidation.Results;

namespace Zebda.Application.Common.Validation;

/// <summary>Shapes FluentValidation failures into the Problem Details <c>errors</c> dictionary (camelCase keys).</summary>
public static class ValidationErrorFormatter
{
    public static Dictionary<string, string[]> ToErrorDictionary(IEnumerable<ValidationFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);

        return failures
            .GroupBy(f => ToCamelCasePath(f.PropertyName), StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => g.Select(f => f.ErrorMessage).Distinct(StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);
    }

    /// <summary>Converts a property path such as <c>Items[2].Quantity</c> to <c>items[2].quantity</c>.</summary>
    public static string ToCamelCasePath(string? propertyPath)
    {
        if (string.IsNullOrEmpty(propertyPath))
        {
            return string.Empty;
        }

        var segments = propertyPath.Split('.');
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.Length > 0 && char.IsUpper(segment[0]))
            {
                segments[i] = string.Concat(char.ToLowerInvariant(segment[0]).ToString(), segment.AsSpan(1));
            }
        }

        return string.Join('.', segments);
    }
}
