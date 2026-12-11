namespace Zebda.Application.Common;

/// <summary>A result with the row version of the resource (the admin <c>ETag</c>).</summary>
public sealed record Versioned<T>(T Value, uint Version);
