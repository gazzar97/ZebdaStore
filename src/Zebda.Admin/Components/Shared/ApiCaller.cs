using Microsoft.AspNetCore.Components;
using MudBlazor;
using Zebda.Admin.Auth;
using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>Outcome of an API call made through <see cref="ApiCaller"/>.</summary>
public sealed record ApiCall<T>(bool Ok, T? Value, ApiProblem? Problem)
{
    public static ApiCall<T> Success(T value) => new(true, value, null);

    public static ApiCall<T> Failure(ApiProblem? problem) => new(false, default, problem);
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
                snackbar.Add(problem?.Title ?? GenericError, Severity.Error);
            }

            return ApiCall<T>.Failure(problem);
        }
        catch (HttpRequestException)
        {
            if (showError)
            {
                snackbar.Add(ConnectionError, Severity.Error);
            }

            return ApiCall<T>.Failure(null);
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

    private void RedirectToLogin()
    {
        var relative = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        navigation.NavigateTo($"/login?returnUrl={Uri.EscapeDataString(relative)}", forceLoad: true);
    }
}
