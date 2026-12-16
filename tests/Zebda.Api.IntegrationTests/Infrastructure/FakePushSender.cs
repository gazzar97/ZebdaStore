using System.Collections.Concurrent;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Notifications.Abstractions;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Records pushes instead of sending them (every test host uses it, so no test reaches Google). Outcomes default to
/// <see cref="PushDeliveryOutcome.Sent"/>; a test can set one per token.
/// </summary>
public sealed class FakePushSender : IPushSender
{
    private readonly ConcurrentQueue<(PushMessage Message, IReadOnlyList<PushTarget> Targets)> _sent = new();
    private readonly ConcurrentDictionary<string, PushDeliveryOutcome> _outcomes = new(StringComparer.Ordinal);

    public IReadOnlyList<(PushMessage Message, IReadOnlyList<PushTarget> Targets)> Sent => _sent.ToArray();

    public void SetOutcome(string token, PushDeliveryOutcome outcome) => _outcomes[token] = outcome;

    public IReadOnlyList<(PushMessage Message, IReadOnlyList<PushTarget> Targets)> For(Guid customerId) =>
        Sent.Where(s => s.Message.CustomerId == customerId).ToList();

    public Task<IReadOnlyList<PushDelivery>> SendAsync(PushMessage message, IReadOnlyList<PushTarget> targets, CancellationToken cancellationToken)
    {
        _sent.Enqueue((message, targets.ToList()));
        IReadOnlyList<PushDelivery> deliveries = targets
            .Select(t => new PushDelivery(t, _outcomes.TryGetValue(t.Token, out var outcome) ? outcome : PushDeliveryOutcome.Sent))
            .ToList();
        return Task.FromResult(deliveries);
    }
}
