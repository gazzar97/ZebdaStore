using Microsoft.AspNetCore.Components;
using MudBlazor;
using Zebda.Admin.Auth;
using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>Outcome of an API call made through <see cref="ApiCaller"/>.</summary>
/// <param name="Error">The Arabic text for a failed call: the API's title, or that there was no usable answer.</param>
/// <param name="ResultUnknown">The call failed without telling whether the API carried it out.</param>
public sealed record ApiCall<T>(bool Ok, T? Value, ApiProblem? Problem, string? Error = null, bool ResultUnknown = false)
{
    public static ApiCall<T> Success(T value) => new(true, value, null);

    public static ApiCall<T> Failure(ApiProblem? problem, string? error = null, bool resultUnknown = false) => new(false, default, problem, error, resultUnknown);
}

/// <summary>
/// Runs API calls for interactive pages: an expired session or a 401 goes to the login page (keeping the return
/// URL), a pending password change goes to <c>/change-password</c>, other Problem Details show their Arabic title.
/// </summary>
public sealed class ApiCaller(IZebdaApiClient api, NavigationManager navigation, ISnackbar snackbar)
{
    public const string GenericError = "حدث خطأ غير متوقع، حاول مرة أخرى لاحقاً";
    public const string ConnectionError = "تعذّر الاتصال بالخادم";

    public IZebdaApiClient Api => api;

    public async Task<ApiCall<T>> CallAsync<T>(Func<IZebdaApiClient, CancellationToken, Task<T>> call, bool showError = true, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(call);

        try
        {
            return ApiCall<T>.Success(await call(api, cancellationToken));
        }
        catch (AdminSessionExpiredException)
        {
            RedirectToLogin();
            return ApiCall<T>.Failure(null);
        }
        catch (ZebdaApiException ex)
        {
            var problem = ex.TryGetProblem(out var parsed) ? parsed : null;
            var error = problem?.Title ?? GenericError;
            if (ex.StatusCode == 401)
            {
                RedirectToLogin();
            }
            else if (problem?.Code == "admin.password_change_required")
            {
                navigation.NavigateTo("/change-password", forceLoad: true);
            }
            else if (showError)
            {
                snackbar.Add(error, Severity.Error);
            }

            return ApiCall<T>.Failure(problem, error, IsResultUnknown(ex.StatusCode, problem));
        }
        catch (Exception ex) when (IsNoAnswer(ex, cancellationToken))
        {
            if (showError)
            {
                snackbar.Add(ConnectionError, Severity.Error);
            }

            return ApiCall<T>.Failure(null, ConnectionError, resultUnknown: true);
        }
    }

    public Task<ApiCall<bool>> CallAsync(Func<IZebdaApiClient, CancellationToken, Task> call, bool showError = true, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(call);

        return CallAsync(
            async (client, token) =>
            {
                await call(client, token);
                return true;
            },
            showError,
            cancellationToken);
    }

    public void Success(string message) => snackbar.Add(message, Severity.Success);

    /// <summary>Not reachable, broken off while reading the answer, or the client's timeout (which is a cancellation nobody asked for).</summary>
    internal static bool IsNoAnswer(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or IOException
        || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    /// <summary>
    /// A server error or timeout, a success whose body could not be read, or an earlier request with the same key that still runs. A 409
    /// without a readable code may be that too. Every other 4xx says that nothing was done.
    /// </summary>
    private static bool IsResultUnknown(int statusCode, ApiProblem? problem) => statusCode switch
    {
        < 400 or 408 or >= 500 => true,
        409 => problem is null or { Code: "common.idempotency_in_progress" },
        _ => false,
    };

    private void RedirectToLogin()
    {
        var relative = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        navigation.NavigateTo($"/login?returnUrl={Uri.EscapeDataString(relative)}", forceLoad: true);
    }
}
