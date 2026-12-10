namespace Zebda.Application.Abstractions;

/// <summary>An SMS to one recipient.</summary>
/// <param name="PhoneE164">Recipient in E.164 form (never log it unmasked).</param>
public sealed record SmsMessage(string PhoneE164, string Text);

/// <summary>SMS provider port (D-014). P1 ships the console sender only.</summary>
public interface ISmsSender
{
    Task SendAsync(SmsMessage message, CancellationToken cancellationToken);
}
