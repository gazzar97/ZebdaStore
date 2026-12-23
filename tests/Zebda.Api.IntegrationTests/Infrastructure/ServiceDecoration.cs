using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Abstractions;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>Hosts whose services fail at a chosen moment (P5 A5), over the shared database.</summary>
internal static class ServiceDecoration
{
    /// <summary>Wraps the registered implementation of <typeparamref name="T"/>.</summary>
    public static void Decorate<T>(this IServiceCollection services, Func<IServiceProvider, T, T> wrap)
        where T : class
    {
        var real = services.Last(d => d.ServiceType == typeof(T));
        services.Remove(real);
        services.AddScoped(provider => wrap(provider, (T)ActivatorUtilities.CreateInstance(provider, real.ImplementationType!)));
    }

    public static WebApplicationFactory<Program> HostWith(this ZebdaApiFactory factory, Action<IServiceCollection> change) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(change));

    /// <summary>A client of <paramref name="host"/> signed in as the user of <paramref name="client"/>.</summary>
    public static HttpClient SameUser(this WebApplicationFactory<Program> host, HttpClient client)
    {
        var same = host.CreateClient();
        same.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", client.DefaultRequestHeaders.Authorization!.Parameter);
        return same;
    }

    public static Task ForgetKeyAsync(this ZebdaApiFactory factory, Guid key) =>
        factory.ExecuteAsync($"DELETE FROM platform.idempotency_keys WHERE key = '{key}'");
}

/// <summary>True for the first call only.</summary>
internal sealed class Once
{
    private int _calls;

    public bool Used => Volatile.Read(ref _calls) > 0;

    public bool Next() => Interlocked.Increment(ref _calls) == 1;
}

/// <summary>The first commit is made but reports an error, as when the connection breaks while it is confirmed.</summary>
internal sealed class CommitThenFailOnce(IUnitOfWork inner, Once failure) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => inner.SaveChangesAsync(cancellationToken);

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        new Transaction(await inner.BeginTransactionAsync(cancellationToken), failure);

    private sealed class Transaction(IUnitOfWorkTransaction inner, Once failure) : IUnitOfWorkTransaction
    {
        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            await inner.CommitAsync(cancellationToken);
            if (failure.Next())
            {
                throw new InvalidOperationException("The commit was made, but its confirmation was lost.");
            }
        }

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}

/// <summary>The first answer cannot be stored; its key stays in progress.</summary>
internal sealed class CompleteFailsOnce(IIdempotencyStore inner, Once failure) : IIdempotencyStore
{
    public Task<IdempotencyBeginResult> TryBeginAsync(string scope, string key, string requestHash, CancellationToken cancellationToken) =>
        inner.TryBeginAsync(scope, key, requestHash, cancellationToken);

    public Task CompleteAsync(string scope, string key, DateTimeOffset token, int responseStatus, string? responseBody, CancellationToken cancellationToken) =>
        failure.Next()
            ? throw new InvalidOperationException("The answer could not be stored.")
            : inner.CompleteAsync(scope, key, token, responseStatus, responseBody, cancellationToken);

    public Task AbandonAsync(string scope, string key, DateTimeOffset token, CancellationToken cancellationToken) =>
        inner.AbandonAsync(scope, key, token, cancellationToken);
}
