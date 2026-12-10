using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Zebda.Application.Abstractions;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>Records SMS messages instead of sending them.</summary>
public sealed partial class FakeSmsSender : ISmsSender
{
    private readonly ConcurrentQueue<SmsMessage> _messages = new();

    public IReadOnlyCollection<SmsMessage> Messages => _messages.ToArray();

    public Task SendAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public IReadOnlyList<SmsMessage> To(string phoneE164) => _messages.Where(m => m.PhoneE164 == phoneE164).ToList();

    /// <summary>The 6-digit code of the latest SMS to <paramref name="phoneE164"/>.</summary>
    public string LastCodeFor(string phoneE164)
    {
        var message = To(phoneE164).LastOrDefault() ?? throw new InvalidOperationException($"No SMS sent to {phoneE164}.");
        return Code().Match(message.Text).Value;
    }

    [GeneratedRegex(@"\d{6}")]
    private static partial Regex Code();
}
