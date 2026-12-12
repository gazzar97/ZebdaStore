using Microsoft.Extensions.Options;
using Zebda.Application.Platform.Contracts;

namespace Zebda.Application.Identity;

/// <summary>The default <c>otp</c> setting (05 §3.9) = the <c>Identity:Otp</c> configuration values.</summary>
internal sealed class OtpSettingsDefaults(IOptions<OtpOptions> options) : IOtpSettingsDefaults
{
    public OtpSettings Defaults
    {
        get
        {
            var value = options.Value;
            return new OtpSettings(value.TtlSeconds, value.MaxAttempts, value.ResendSeconds, value.MaxPerHour);
        }
    }
}
