using System.Collections.Concurrent;
using Zebda.Application.Identity.Contracts;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>Blocks account deletion for the customers a test adds (stands in for the P4/P5 blockers).</summary>
public sealed class TestDeletionBlocker : IAccountDeletionBlocker
{
    private readonly ConcurrentDictionary<Guid, bool> _blocked = new();

    public void Block(Guid customerId) => _blocked[customerId] = true;

    public Task<bool> IsBlockingAsync(Guid customerId, CancellationToken cancellationToken) =>
        Task.FromResult(_blocked.ContainsKey(customerId));
}
