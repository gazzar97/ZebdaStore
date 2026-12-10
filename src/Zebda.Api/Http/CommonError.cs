namespace Zebda.Api.Http;

/// <summary>A platform-wide error (docs/06 §1.1) with its HTTP status and Arabic title.</summary>
public sealed record CommonError(string Code, string Title, int Status);
