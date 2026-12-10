using Microsoft.Extensions.Logging;
using Zebda.Application.Abstractions;
using Zebda.Domain.Identity;

namespace Zebda.Infrastructure.Sms;

/// <summary>
/// Development SMS provider: writes the message (including the OTP code — that is its purpose) to the log with the
/// phone number masked. Never allowed in Production.
/// </summary>
public sealed partial class ConsoleSmsSender(ILogger<ConsoleSmsSender> logger) : ISmsSender
{
    public Task SendAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        var phone = PhoneNumber.Parse(message.PhoneE164);
        LogSms(logger, phone.IsSuccess ? phone.Value.Masked : "(invalid)", message.Text);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SMS (console provider) to {MaskedPhone}: {SmsText}")]
    private static partial void LogSms(ILogger logger, string maskedPhone, string smsText);
}
