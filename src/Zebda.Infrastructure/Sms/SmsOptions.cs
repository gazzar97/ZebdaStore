using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Zebda.Infrastructure.Sms;

/// <summary>SMS provider selection (section <c>Sms</c>). Only <c>Console</c> exists in P1; a real provider comes with P7.2.</summary>
public sealed class SmsOptions
{
    public const string SectionName = "Sms";

    public const string ConsoleProvider = "Console";

    public string Provider { get; set; } = ConsoleProvider;
}

/// <summary>Fails start-up for unknown providers and for the console provider in Production.</summary>
public sealed class SmsOptionsValidator(IHostEnvironment environment) : IValidateOptions<SmsOptions>
{
    public ValidateOptionsResult Validate(string? name, SmsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!string.Equals(options.Provider, SmsOptions.ConsoleProvider, StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail($"Sms:Provider '{options.Provider}' is not supported; use '{SmsOptions.ConsoleProvider}'.");
        }

        return environment.IsProduction()
            ? ValidateOptionsResult.Fail("Sms:Provider 'Console' must not be used in Production.")
            : ValidateOptionsResult.Success;
    }
}
