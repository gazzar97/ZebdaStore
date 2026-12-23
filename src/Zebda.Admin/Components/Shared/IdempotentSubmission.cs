using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>
/// Sends a dialog's request with an <c>Idempotency-Key</c>. The API stores 400, 409 and 422 answers for the key, so every
/// submission gets a new one, except when its result is unknown: then only the same request can be repeated, with the same key,
/// because a new key could apply it twice.
/// </summary>
public sealed class IdempotentSubmission<T>(ApiCaller caller)
{
    private Func<IZebdaApiClient, CancellationToken, Task<T>>? _request;

    public bool Sending { get; private set; }

    /// <summary>The request may or may not have been applied.</summary>
    public bool ResultUnknown { get; private set; }

    /// <summary>The input must not change: it is being sent, or belongs to a request whose result is unknown.</summary>
    public bool Locked => Sending || ResultUnknown;

    /// <summary>Sends a new request; <c>null</c> (nothing is sent) while <see cref="Locked"/>.</summary>
    public async Task<ApiCall<T>?> SendAsync(Func<IZebdaApiClient, Guid, CancellationToken, Task<T>> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (Locked)
        {
            return null;
        }

        var key = Guid.NewGuid();
        _request = (api, cancellationToken) => call(api, key, cancellationToken);
        return await RunAsync(_request);
    }

    /// <summary>Repeats the request whose result is unknown; <c>null</c> (nothing is sent) when there is none.</summary>
    public async Task<ApiCall<T>?> RetryAsync() =>
        ResultUnknown && !Sending && _request is { } request ? await RunAsync(request) : null;

    private async Task<ApiCall<T>> RunAsync(Func<IZebdaApiClient, CancellationToken, Task<T>> request)
    {
        Sending = true;
        try
        {
            var result = await caller.CallAsync(request, showError: false);

            // Once unknown, only an answer about this key settles it: a 401, 403 or 429 comes before the key is looked at.
            ResultUnknown = !result.Ok && (result.ResultUnknown || (ResultUnknown && result.Problem is not { Status: 400 or 409 or 422 }));
            return result;
        }
        finally
        {
            Sending = false;
        }
    }
}
