using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 18 (P3 F3): only the request that owns the in-progress row (its token) can complete or abandon it.</summary>
[Collection(ApiCollection.Name)]
public class IdempotencyTokenTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<T> WithStoreAsync<T>(Func<IIdempotencyStore, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<IIdempotencyStore>());
    }

    private async Task WithStoreAsync(Func<IIdempotencyStore, Task> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<IIdempotencyStore>());
    }

    [Fact]
    public async Task LateCompleteOrAbandon_AfterATakeover_ChangesNothing()
    {
        var scopeName = "test:POST /token/" + Guid.NewGuid().ToString("N");
        var key = Guid.NewGuid().ToString();

        var original = await WithStoreAsync(s => s.TryBeginAsync(scopeName, key, "hash", Ct));
        original.Status.ShouldBe(IdempotencyBeginStatus.Started);
        original.Token.ShouldNotBeNull();

        IdempotencyBeginResult takeover;
        using (factory.Clock.Travel(TimeSpan.FromSeconds(121)))
        {
            takeover = await WithStoreAsync(s => s.TryBeginAsync(scopeName, key, "hash", Ct));
        }

        takeover.Status.ShouldBe(IdempotencyBeginStatus.Started);
        takeover.Token.ShouldNotBe(original.Token);

        await WithStoreAsync(s => s.CompleteAsync(scopeName, key, original.Token!.Value, 201, "{\"late\":true}", Ct));
        await WithStoreAsync(s => s.AbandonAsync(scopeName, key, original.Token!.Value, Ct));
        (await WithStoreAsync(s => s.TryBeginAsync(scopeName, key, "hash", Ct))).Status.ShouldBe(IdempotencyBeginStatus.InProgress);

        await WithStoreAsync(s => s.CompleteAsync(scopeName, key, takeover.Token!.Value, 201, "{\"owner\":true}", Ct));
        var replay = await WithStoreAsync(s => s.TryBeginAsync(scopeName, key, "hash", Ct));
        replay.Status.ShouldBe(IdempotencyBeginStatus.Completed);
        replay.ResponseBody!.Replace(" ", string.Empty, StringComparison.Ordinal).ShouldBe("{\"owner\":true}");

        // A completed row is never abandoned by a stale owner either.
        await WithStoreAsync(s => s.AbandonAsync(scopeName, key, takeover.Token!.Value, Ct));
        (await WithStoreAsync(s => s.TryBeginAsync(scopeName, key, "hash", Ct))).Status.ShouldBe(IdempotencyBeginStatus.Completed);
    }

    [Fact]
    public async Task OwnerAbandon_ReleasesTheKey()
    {
        var scopeName = "test:POST /token/" + Guid.NewGuid().ToString("N");
        var key = Guid.NewGuid().ToString();

        var begin = await WithStoreAsync(s => s.TryBeginAsync(scopeName, key, "hash", Ct));
        await WithStoreAsync(s => s.AbandonAsync(scopeName, key, begin.Token!.Value, Ct));

        (await WithStoreAsync(s => s.TryBeginAsync(scopeName, key, "hash", Ct))).Status.ShouldBe(IdempotencyBeginStatus.Started);
    }
}
