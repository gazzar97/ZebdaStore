namespace Zebda.Infrastructure.Jobs;

/// <summary>Hangfire settings (section <c>Hangfire</c>).</summary>
public sealed class HangfireOptions
{
    public const string SectionName = "Hangfire";

    /// <summary>Run a Hangfire server in this process (default <c>true</c>).</summary>
    public bool ServerEnabled { get; set; } = true;
}
