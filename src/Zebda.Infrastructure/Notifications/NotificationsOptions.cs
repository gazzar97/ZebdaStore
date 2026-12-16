using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Zebda.Infrastructure.Notifications;

/// <summary>Section <c>Notifications</c> (04 §4.10, D-053): push provider and in-app retention.</summary>
public sealed class NotificationsOptions
{
    public const string SectionName = "Notifications";

    public PushOptions Push { get; set; } = new();

    /// <summary>In-app notifications older than this are purged daily (05 §3.8).</summary>
    public int RetentionDays { get; set; } = 90;
}

/// <summary><c>Notifications:Push</c>.</summary>
public sealed class PushOptions
{
    public const string ConsoleProvider = "Console";
    public const string FcmProvider = "Fcm";

    /// <summary><c>Console</c> (logs type and customer id only; Development/Testing) or <c>Fcm</c>.</summary>
    public string Provider { get; set; } = ConsoleProvider;

    public FcmOptions Fcm { get; set; } = new();
}

/// <summary><c>Notifications:Push:Fcm</c>: one Firebase project per environment.</summary>
public sealed class FcmOptions
{
    public string? ProjectId { get; set; }

    /// <summary>The service-account JSON (single line). A secret: environment/Railway only, never committed, never logged.</summary>
    public string? ServiceAccountJson { get; set; }

    public int TimeoutSeconds { get; set; } = 10;
}

/// <summary>
/// Same rule as SMS: start-up fails for an unknown provider, for <c>Console</c> in Production and for <c>Fcm</c>
/// without both the project id and the service-account JSON; ranges of the numeric settings.
/// </summary>
public sealed class NotificationsOptionsValidator(IHostEnvironment environment) : IValidateOptions<NotificationsOptions>
{
    public ValidateOptionsResult Validate(string? name, NotificationsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        if (options.RetentionDays is < 7 or > 3650)
        {
            failures.Add("Notifications:RetentionDays must be between 7 and 3650.");
        }

        var push = options.Push ?? new PushOptions();
        var fcm = push.Fcm ?? new FcmOptions();
        if (fcm.TimeoutSeconds is < 1 or > 60)
        {
            failures.Add("Notifications:Push:Fcm:TimeoutSeconds must be between 1 and 60.");
        }

        if (string.Equals(push.Provider, PushOptions.ConsoleProvider, StringComparison.OrdinalIgnoreCase))
        {
            if (environment.IsProduction())
            {
                failures.Add("Notifications:Push:Provider 'Console' must not be used in Production.");
            }
        }
        else if (string.Equals(push.Provider, PushOptions.FcmProvider, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(fcm.ProjectId) || string.IsNullOrWhiteSpace(fcm.ServiceAccountJson))
            {
                failures.Add("Notifications:Push:Provider 'Fcm' needs Notifications:Push:Fcm:ProjectId and Notifications:Push:Fcm:ServiceAccountJson.");
            }
        }
        else
        {
            failures.Add($"Notifications:Push:Provider '{push.Provider}' is not supported; use '{PushOptions.ConsoleProvider}' or '{PushOptions.FcmProvider}'.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
