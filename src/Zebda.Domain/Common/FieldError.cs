namespace Zebda.Domain.Common;

/// <summary>One failed field rule (camelCase path + Arabic message).</summary>
public sealed record FieldError(string Field, string Message);
