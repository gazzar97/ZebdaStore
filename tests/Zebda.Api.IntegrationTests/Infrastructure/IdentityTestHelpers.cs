using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Infrastructure;

public sealed record CustomerSession(Guid CustomerId, string Phone, string DeviceId, string AccessToken, string RefreshToken);

public sealed record AdminAccount(Guid Id, string Email, string Password);

public sealed record AdminSession(AdminAccount Account, string AccessToken, string RefreshToken, JsonElement Body);

/// <summary>Customer/admin sign-in helpers for integration tests (no shortcuts around the API for tokens).</summary>
public static class IdentityTestHelpers
{
    public const string StrongPassword = "Strong-Password-2026!";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // The eight digits after 010 never start with 0: a few tests write their own 0100… numbers.
    private const int FirstPhone = 10_000_000;
    private const int PhoneCount = 90_000_000;

    private static long _lastPhone = RandomNumberGenerator.GetInt32(PhoneCount);

    /// <summary>
    /// A valid local number, e.g. <c>01012345678</c>, that no other call in this run gets. A repeated number would meet the OTP limit of
    /// the earlier one, for good when a test froze the clock in the future.
    /// </summary>
    public static string RandomLocalPhone() =>
        "010" + (FirstPhone + (Interlocked.Increment(ref _lastPhone) % PhoneCount)).ToString("D8", System.Globalization.CultureInfo.InvariantCulture);

    public static string ToE164(string localPhone) => "+2" + localPhone;

    public static HttpClient Client(this ZebdaApiFactory factory, string? bearer = null, string? ip = null)
    {
        var client = factory.CreateClient();
        if (bearer is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (ip is not null)
        {
            client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, ip);
        }

        return client;
    }

    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

    public static async Task<JsonElement> RequestOtpAsync(this ZebdaApiFactory factory, string phone)
    {
        var response = await factory.Client().PostAsJsonAsync("/api/v1/auth/otp/request", new { phone }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    public static Task<HttpResponseMessage> VerifyOtpAsync(this ZebdaApiFactory factory, Guid challengeId, string code, string deviceId, string platform = "Android") =>
        factory.Client().PostAsJsonAsync("/api/v1/auth/otp/verify", new { challengeId, code, deviceId, platform }, Ct);

    /// <summary>OTP request + verify through the API; the code is read from the fake SMS sender.</summary>
    public static async Task<CustomerSession> SignInCustomerAsync(this ZebdaApiFactory factory, string? phone = null, string? deviceId = null, string platform = "Android")
    {
        phone ??= RandomLocalPhone();
        deviceId ??= "device-" + Guid.NewGuid().ToString("N");
        var challenge = await factory.RequestOtpAsync(phone);
        var code = factory.Sms.LastCodeFor(ToE164(phone));

        var response = await factory.VerifyOtpAsync(challenge.GetProperty("challengeId").GetGuid(), code, deviceId, platform);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        return new CustomerSession(
            body.GetProperty("customer").GetProperty("id").GetGuid(),
            phone,
            deviceId,
            body.GetProperty("accessToken").GetString()!,
            body.GetProperty("refreshToken").GetString()!);
    }

    /// <summary>Signs in and completes the profile (<c>PUT /me</c>).</summary>
    public static async Task<CustomerSession> SignInCompleteCustomerAsync(this ZebdaApiFactory factory, string fullName = "أحمد علي")
    {
        var session = await factory.SignInCustomerAsync();
        var response = await factory.Client(session.AccessToken).PutAsJsonAsync("/api/v1/me", new { fullName }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return session;
    }

    public static Task<HttpResponseMessage> LoginOptionsAsync(this ZebdaApiFactory factory, string phone, string? ip = null) =>
        factory.Client(ip: ip).PostAsJsonAsync("/api/v1/auth/login/options", new { phone }, Ct);

    public static Task<HttpResponseMessage> PasswordLoginAsync(
        this ZebdaApiFactory factory, string phone, string password, string? deviceId = null, string platform = "Android", string? ip = null) =>
        factory.Client(ip: ip).PostAsJsonAsync(
            "/api/v1/auth/password/login", new { phone, password, deviceId = deviceId ?? "device-" + Guid.NewGuid().ToString("N"), platform }, Ct);

    public static Task<HttpResponseMessage> SetPasswordAsync(this ZebdaApiFactory factory, string accessToken, string newPassword, string? currentPassword = null) =>
        factory.Client(accessToken).PutAsJsonAsync("/api/v1/me/password", new { newPassword, currentPassword }, Ct);

    public static Task<HttpResponseMessage> RefreshCustomerAsync(this ZebdaApiFactory factory, string refreshToken, string deviceId) =>
        factory.Client().PostAsJsonAsync("/api/v1/auth/token/refresh", new { refreshToken, deviceId }, Ct);

    /// <summary>OTP sign-in followed by <c>PUT /me/password</c> (D-055).</summary>
    public static async Task<CustomerSession> SignInCustomerWithPasswordAsync(this ZebdaApiFactory factory, string password, string? phone = null)
    {
        var session = await factory.SignInCustomerAsync(phone);
        var response = await factory.SetPasswordAsync(session.AccessToken, password);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
        return session;
    }

    /// <summary>Password login that must succeed; returns the session.</summary>
    public static async Task<CustomerSession> PasswordSignInAsync(this ZebdaApiFactory factory, string phone, string password, string? deviceId = null)
    {
        deviceId ??= "device-" + Guid.NewGuid().ToString("N");
        var response = await factory.PasswordLoginAsync(phone, password, deviceId);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        return new CustomerSession(
            body.GetProperty("customer").GetProperty("id").GetGuid(),
            phone,
            deviceId,
            body.GetProperty("accessToken").GetString()!,
            body.GetProperty("refreshToken").GetString()!);
    }

    public static async Task SetCustomerStatusAsync(this ZebdaApiFactory factory, Guid customerId, CustomerStatus status, DateTimeOffset? deletionRequestedAt = null)
    {
        await using var db = factory.CreateDbContext();
        await db.Customers.Where(c => c.Id == customerId).ExecuteUpdateAsync(
            s => s.SetProperty(c => c.Status, status).SetProperty(c => c.DeletionRequestedAt, deletionRequestedAt),
            Ct);
    }

    /// <summary>Creates an active admin with the given system/custom roles directly in the DB.</summary>
    public static async Task<AdminAccount> CreateAdminAsync(this ZebdaApiFactory factory, string[] roleNames, bool mustChangePassword = false, string? password = null)
    {
        password ??= StrongPassword;
        var email = $"admin-{Guid.NewGuid():N}@zebda.test";
        var hasher = factory.Services.GetRequiredService<IPasswordHasher>();

        await using var db = factory.CreateDbContext();
        var roleIds = await db.AdminRoles.Where(r => roleNames.Contains(r.Name)).Select(r => r.Id).ToListAsync(Ct);
        roleIds.Count.ShouldBe(roleNames.Length);

        var admin = AdminUser.Create(email, "مسؤول تجربة", hasher.Hash(password), mustChangePassword, DateTimeOffset.UtcNow);
        admin.AssignRoles(roleIds, DateTimeOffset.UtcNow);
        db.AdminUsers.Add(admin);
        await db.SaveChangesAsync(Ct);
        return new AdminAccount(admin.Id, email, password);
    }

    public static Task<HttpResponseMessage> AdminLoginAsync(this ZebdaApiFactory factory, string email, string password, string? ip = null) =>
        factory.Client(ip: ip).PostAsJsonAsync("/api/v1/admin/auth/login", new { email, password }, Ct);

    public static async Task<AdminSession> SignInAdminAsync(this ZebdaApiFactory factory, AdminAccount account)
    {
        var response = await factory.AdminLoginAsync(account.Email, account.Password);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct) + factory.RecentErrors());
        var body = await response.JsonAsync();
        return new AdminSession(account, body.GetProperty("accessToken").GetString()!, body.GetProperty("refreshToken").GetString()!, body);
    }

    /// <summary>A fresh Super Admin (no forced password change) signed in through the API.</summary>
    public static async Task<AdminSession> SignInSuperAdminAsync(this ZebdaApiFactory factory) =>
        await factory.SignInAdminAsync(await factory.CreateAdminAsync(["SuperAdmin"]));

    /// <summary>Decodes a JWT payload (no validation) for claim assertions.</summary>
    public static JsonElement JwtPayload(string token)
    {
        var payload = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        return JsonDocument.Parse(Convert.FromBase64String(payload)).RootElement.Clone();
    }

    public static JsonElement JwtHeader(string token)
    {
        var header = token.Split('.')[0].Replace('-', '+').Replace('_', '/');
        header = header.PadRight(header.Length + ((4 - (header.Length % 4)) % 4), '=');
        return JsonDocument.Parse(Convert.FromBase64String(header)).RootElement.Clone();
    }

    public static byte[] Sha256(string value) => SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
}

/// <summary>Admin API helpers (role lookup, If-Match requests, refresh).</summary>
public static class AdminTestHelpers
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<Guid> RoleIdAsync(this ZebdaApiFactory factory, string name)
    {
        await using var db = factory.CreateDbContext();
        return await db.AdminRoles.Where(r => r.Name == name).Select(r => r.Id).SingleAsync(Ct);
    }

    public static Task<HttpResponseMessage> AdminRefreshAsync(this ZebdaApiFactory factory, string refreshToken) =>
        factory.Client().PostAsJsonAsync("/api/v1/admin/auth/refresh", new { refreshToken }, Ct);

    public static Task<HttpResponseMessage> SendJsonAsync(this HttpClient client, HttpMethod method, string url, object? body, string? ifMatch = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return client.SendAsync(request, Ct);
    }

    public static string ETag(this HttpResponseMessage response) => response.Headers.ETag!.ToString();
}

internal static class DiagnosticsExtensions
{
    /// <summary>The last error-level log events (with exceptions) for assertion messages.</summary>
    public static string RecentErrors(this ZebdaApiFactory factory) =>
        string.Join(
            Environment.NewLine,
            factory.Logs.Events.Where(e => e.Level >= Serilog.Events.LogEventLevel.Error).TakeLast(3).Select(e => e.RenderMessage() + " " + e.Exception));
}
