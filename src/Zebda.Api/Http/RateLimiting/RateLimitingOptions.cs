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

/// <summary>A named fixed-window policy (section <c>RateLimiting:Policies:&lt;name&gt;</c>), bound as named options.</summary>
public sealed class RateLimitPolicyOptions
{
    public const string SectionPrefix = "RateLimiting:Policies:";

    [Range(1, int.MaxValue)]
    public int PermitLimit { get; set; }

    [Range(1, 86400)]
    public int WindowSeconds { get; set; }
}
