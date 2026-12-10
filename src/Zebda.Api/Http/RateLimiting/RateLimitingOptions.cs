using System.ComponentModel.DataAnnotations;

namespace Zebda.Api.Http.RateLimiting;

/// <summary>Global default limiter (section <c>RateLimiting:Default</c>).</summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting:Default";

    [Range(1, int.MaxValue)]
    public int PermitLimit { get; set; } = 300;

    [Range(1, 86400)]
    public int WindowSeconds { get; set; } = 60;
}
