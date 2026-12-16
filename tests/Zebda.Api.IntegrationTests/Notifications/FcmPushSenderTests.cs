using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Infrastructure.Notifications;

namespace Zebda.Api.IntegrationTests.Notifications;

/// <summary>P4 Part B AC 4 (sender part): the FCM HTTP v1 adapter against a fake handler — no test reaches Google.</summary>
public class FcmPushSenderTests
{
    private const string AccessToken = "ya29.access-token-secret";
    private const string Title = "تحديث طلبك ZB-260042";
    private const string Body = "طلبك في الطريق 🚚 جهّز المبلغ للدفع عند الاستلام";

    private static readonly PushMessage Message = new(
        Guid.Parse("01a27d13-0b38-7da8-8ccd-709955d0ebc8"), Guid.Parse("01a27d13-0903-7358-8c5d-a3a222ccf37b"), "OrderStatus", Title, Body, "/orders/01a27d13-0d7a-75be-a161-19a7c22f4f0a");

    private static readonly PushTarget Android = new(Guid.CreateVersion7(), "fcm-token-android-secret", DevicePlatformKind.Android);
    private static readonly PushTarget Ios = new(Guid.CreateVersion7(), "fcm-token-ios-secret", DevicePlatformKind.Ios);
    private static readonly PushTarget Web = new(Guid.CreateVersion7(), "fcm-token-web-secret", DevicePlatformKind.Web);

    private readonly CapturingLoggerProvider _logs = new();
    private readonly CountingTokenSource _tokens = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IOptions<NotificationsOptions> Options(string projectId = "zebda-dev") =>
        Microsoft.Extensions.Options.Options.Create(new NotificationsOptions
        {
            Push = new PushOptions { Provider = PushOptions.FcmProvider, Fcm = new FcmOptions { ProjectId = projectId, ServiceAccountJson = "{}" } },
        });

    private FcmPushSender Sender(FakeHttpHandler handler, TimeSpan? timeout = null, IFcmAccessTokenSource? tokens = null, string projectId = "zebda-dev") =>
        new(
            new HttpClient(handler) { BaseAddress = new Uri(FcmPushSender.BaseAddress), Timeout = timeout ?? TimeSpan.FromSeconds(10) },
            tokens ?? _tokens,
            Options(projectId),
            _logs.For<FcmPushSender>());

    private static string FcmError(int code, string status, string? errorCode)
    {
        var detail = errorCode is null
            ? new Dictionary<string, string> { ["@type"] = "type.googleapis.com/google.firebase.fcm.v1.FcmError" }
            : new Dictionary<string, string> { ["@type"] = "type.googleapis.com/google.firebase.fcm.v1.FcmError", ["errorCode"] = errorCode };
        return JsonSerializer.Serialize(new { error = new { code, message = "Requested entity was not found.", status, details = new[] { detail } } });
    }

    [Fact]
    public async Task Send_PostsTheV1Message_WithTheBearerToken()
    {
        var handler = FakeHttpHandler.Always(HttpStatusCode.OK, """{"name":"projects/zebda-dev/messages/1"}""");

        var deliveries = await Sender(handler, projectId: "zebda dev").SendAsync(Message, [Android], Ct);

        deliveries.ShouldBe([new PushDelivery(Android, PushDeliveryOutcome.Sent)]);
        var (request, body) = handler.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.RequestUri!.AbsoluteUri.ShouldBe("https://fcm.googleapis.com/v1/projects/zebda%20dev/messages:send");
        request.Headers.Authorization!.Scheme.ShouldBe("Bearer");
        request.Headers.Authorization.Parameter.ShouldBe(AccessToken);
        request.Content!.Headers.ContentType!.MediaType.ShouldBe("application/json");

        using var json = JsonDocument.Parse(body);
        var message = json.RootElement.GetProperty("message");
        json.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(["message"]);
        message.EnumerateObject().Select(p => p.Name).ShouldBe(["token", "notification", "data", "android"]);
        message.GetProperty("token").GetString().ShouldBe(Android.Token);
        message.GetProperty("notification").GetRawText().ShouldBe(JsonSerializer.Serialize(new { title = Title, body = Body }));
        var data = message.GetProperty("data");
        data.EnumerateObject().Select(p => (p.Name, p.Value.GetString())).ShouldBe(
            [("notificationId", Message.NotificationId.ToString()), ("type", "OrderStatus"), ("deepLink", Message.DeepLink)]);
        message.GetProperty("android").GetProperty("priority").GetString().ShouldBe("HIGH");
        message.GetProperty("android").GetProperty("notification").GetProperty("channel_id").GetString().ShouldBe("orders");
    }

    [Fact]
    public async Task EveryTarget_GetsItsOwnRequest_AndOneAccessTokenIsUsedForAll()
    {
        var handler = FakeHttpHandler.Always(HttpStatusCode.OK);

        await Sender(handler).SendAsync(Message, [Android, Ios, Web], Ct);

        handler.Requests.Select(r => JsonDocument.Parse(r.Body).RootElement.GetProperty("message").GetProperty("token").GetString())
            .ShouldBe([Android.Token, Ios.Token, Web.Token]);
        _tokens.Calls.ShouldBe(1);
    }

    [Theory]
    [InlineData(404, "NOT_FOUND", "UNREGISTERED", PushDeliveryOutcome.InvalidToken)]
    [InlineData(400, "INVALID_ARGUMENT", "INVALID_ARGUMENT", PushDeliveryOutcome.InvalidToken)]
    [InlineData(400, "INVALID_ARGUMENT", null, PushDeliveryOutcome.InvalidToken)]
    [InlineData(404, "NOT_FOUND", null, PushDeliveryOutcome.Failed)]
    [InlineData(400, "FAILED_PRECONDITION", null, PushDeliveryOutcome.Failed)]
    [InlineData(401, "UNAUTHENTICATED", "THIRD_PARTY_AUTH_ERROR", PushDeliveryOutcome.Failed)]
    [InlineData(403, "PERMISSION_DENIED", "SENDER_ID_MISMATCH", PushDeliveryOutcome.Failed)]
    [InlineData(429, "RESOURCE_EXHAUSTED", "QUOTA_EXCEEDED", PushDeliveryOutcome.Failed)]
    [InlineData(500, "INTERNAL", "INTERNAL", PushDeliveryOutcome.Failed)]
    [InlineData(503, "UNAVAILABLE", "UNAVAILABLE", PushDeliveryOutcome.Failed)]
    public async Task ErrorResponses_MapToTheOutcome(int status, string fcmStatus, string? errorCode, PushDeliveryOutcome expected)
    {
        var handler = FakeHttpHandler.Always((HttpStatusCode)status, FcmError(status, fcmStatus, errorCode));

        var deliveries = await Sender(handler).SendAsync(Message, [Android], Ct);

        deliveries.ShouldBe([new PushDelivery(Android, expected)]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    public async Task UnreadableErrorBody_IsFailed(string body)
    {
        var handler = new FakeHttpHandler((_, _, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(body) }));

        (await Sender(handler).SendAsync(Message, [Android], Ct)).Single().Outcome.ShouldBe(PushDeliveryOutcome.Failed);
    }

    [Fact]
    public async Task ErrorWithoutTheErrorObject_IsFailed()
    {
        var handler = FakeHttpHandler.Always(HttpStatusCode.BadRequest, """{"message":"bad"}""");

        (await Sender(handler).SendAsync(Message, [Android], Ct)).Single().Outcome.ShouldBe(PushDeliveryOutcome.Failed);
    }

    [Fact]
    public async Task Timeout_IsFailed_AndTheNextTargetIsStillSent()
    {
        var handler = new FakeHttpHandler(async (request, body, ct) =>
        {
            if (body.Contains(Android.Token, StringComparison.Ordinal))
            {
                await Task.Delay(Timeout.Infinite, ct);
            }

            return FakeHttpHandler.Json(HttpStatusCode.OK, "{}");
        });

        var deliveries = await Sender(handler, TimeSpan.FromMilliseconds(200)).SendAsync(Message, [Android, Ios], Ct);

        deliveries.ShouldBe([new PushDelivery(Android, PushDeliveryOutcome.Failed), new PushDelivery(Ios, PushDeliveryOutcome.Sent)]);
        _logs.Entries.ShouldContain(e => e.Contains("timeout", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NetworkError_IsFailed()
    {
        var handler = new FakeHttpHandler((_, _, _) => throw new HttpRequestException(HttpRequestError.ConnectionError, "refused"));

        (await Sender(handler).SendAsync(Message, [Android], Ct)).Single().Outcome.ShouldBe(PushDeliveryOutcome.Failed);
    }

    [Fact]
    public async Task MixedOutcomes_AreReportedPerTarget_InTargetOrder()
    {
        var handler = new FakeHttpHandler((_, body, _) => Task.FromResult(
            body.Contains(Android.Token, StringComparison.Ordinal) ? FakeHttpHandler.Json(HttpStatusCode.NotFound, FcmError(404, "NOT_FOUND", "UNREGISTERED"))
            : body.Contains(Ios.Token, StringComparison.Ordinal) ? FakeHttpHandler.Json(HttpStatusCode.OK, "{}")
            : FakeHttpHandler.Json(HttpStatusCode.InternalServerError, FcmError(500, "INTERNAL", null))));

        var deliveries = await Sender(handler).SendAsync(Message, [Android, Ios, Web], Ct);

        deliveries.ShouldBe(
        [
            new PushDelivery(Android, PushDeliveryOutcome.InvalidToken),
            new PushDelivery(Ios, PushDeliveryOutcome.Sent),
            new PushDelivery(Web, PushDeliveryOutcome.Failed),
        ]);
        _logs.Entries.ShouldContain(e => e.Contains("1 sent, 1 invalid token(s), 1 failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NoTargets_SendsNothing_AndNeedsNoAccessToken()
    {
        var handler = FakeHttpHandler.Always(HttpStatusCode.OK);

        (await Sender(handler).SendAsync(Message, [], Ct)).ShouldBeEmpty();

        handler.Requests.ShouldBeEmpty();
        _tokens.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task NoAccessToken_MarksEveryTargetFailed_WithoutThrowing()
    {
        var handler = FakeHttpHandler.Always(HttpStatusCode.OK);
        var broken = new CountingTokenSource(new InvalidOperationException("private_key ... -----BEGIN PRIVATE KEY----- secret"));

        var deliveries = await Sender(handler, tokens: broken).SendAsync(Message, [Android, Ios], Ct);

        deliveries.Select(d => d.Outcome).ShouldBe([PushDeliveryOutcome.Failed, PushDeliveryOutcome.Failed]);
        handler.Requests.ShouldBeEmpty();
        _logs.Entries.ShouldContain(e => e.Contains("InvalidOperationException", StringComparison.Ordinal));
        _logs.Entries.ShouldAllBe(e => !e.Contains("PRIVATE KEY", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CallerCancellation_IsNotSwallowed()
    {
        using var cts = new CancellationTokenSource();
        var handler = new FakeHttpHandler(async (_, _, ct) =>
        {
            await cts.CancelAsync();
            await Task.Delay(Timeout.Infinite, ct);
            return FakeHttpHandler.Json(HttpStatusCode.OK, "{}");
        });

        await Should.ThrowAsync<OperationCanceledException>(() => Sender(handler).SendAsync(Message, [Android], cts.Token));
    }

    [Fact]
    public async Task Logs_NeverContainATokenTitleOrBody()
    {
        var handler = new FakeHttpHandler((_, body, _) => Task.FromResult(
            body.Contains(Android.Token, StringComparison.Ordinal) ? FakeHttpHandler.Json(HttpStatusCode.NotFound, FcmError(404, "NOT_FOUND", "UNREGISTERED"))
            : FakeHttpHandler.Json(HttpStatusCode.ServiceUnavailable, FcmError(503, "UNAVAILABLE", null))));

        await Sender(handler).SendAsync(Message, [Android, Ios], Ct);

        _logs.Entries.ShouldNotBeEmpty();
        _logs.Entries.ShouldContain(e => e.Contains(Android.DeviceId.ToString(), StringComparison.Ordinal) && e.Contains("UNREGISTERED", StringComparison.Ordinal));
        AssertNoSecrets(_logs.Entries);
    }

    [Fact]
    public async Task ConsoleSender_LogsTypeCustomerAndDeviceCountOnly_AndReportsSent()
    {
        var sender = new ConsolePushSender(_logs.For<ConsolePushSender>());

        var deliveries = await sender.SendAsync(Message, [Android, Ios], Ct);

        deliveries.ShouldBe([new PushDelivery(Android, PushDeliveryOutcome.Sent), new PushDelivery(Ios, PushDeliveryOutcome.Sent)]);
        var entry = _logs.Entries.ShouldHaveSingleItem();
        entry.ShouldContain("OrderStatus");
        entry.ShouldContain(Message.CustomerId.ToString());
        entry.ShouldContain("on 2 device(s)");
        AssertNoSecrets(_logs.Entries);
    }

    [Fact]
    public void Records_DoNotPrintSecrets()
    {
        Android.ToString().ShouldNotContain(Android.Token);
        Message.ToString().ShouldNotContain(Title);
        Message.ToString().ShouldNotContain("الطريق");
    }

    private static void AssertNoSecrets(IReadOnlyList<string> entries)
    {
        foreach (var secret in new[] { Android.Token, Ios.Token, AccessToken, Title, "الطريق", Message.DeepLink })
        {
            entries.ShouldAllBe(e => !e.Contains(secret, StringComparison.Ordinal), secret);
        }
    }

    private sealed class CountingTokenSource(Exception? failure = null) : IFcmAccessTokenSource
    {
        private int _calls;

        public int Calls => _calls;

        public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            return failure is null ? Task.FromResult(AccessToken) : Task.FromException<string>(failure);
        }
    }
}

/// <summary>B1 review condition (a): the Google credential is built on the first send and caches its access token.</summary>
public class GoogleFcmAccessTokenSourceTests
{
    private const string TokenUri = "https://oauth2.zebda.test/token";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string ServiceAccountJson()
    {
        using var rsa = RSA.Create(2048);
        return JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["type"] = "service_account",
            ["project_id"] = "zebda-test",
            ["private_key_id"] = "key-1",
            ["private_key"] = rsa.ExportPkcs8PrivateKeyPem(),
            ["client_email"] = "push@zebda-test.iam.gserviceaccount.com",
            ["client_id"] = "1",
            ["token_uri"] = TokenUri,
        });
    }

    private static (GoogleFcmAccessTokenSource Source, FakeHttpHandler TokenEndpoint) Create(string? json, int expiresInSeconds = 3600)
    {
        var counter = 0;
        var endpoint = new FakeHttpHandler((_, _, _) =>
        {
            var n = Interlocked.Increment(ref counter);
            return Task.FromResult(FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"access_token":"ya29.token-{{n}}","expires_in":{{expiresInSeconds}},"token_type":"Bearer"}"""));
        });
        var options = Options.Create(new NotificationsOptions
        {
            Push = new PushOptions { Provider = PushOptions.FcmProvider, Fcm = new FcmOptions { ProjectId = "zebda-test", ServiceAccountJson = json } },
        });
        return (new GoogleFcmAccessTokenSource(options, new FakeGoogleHttpClientFactory(endpoint)), endpoint);
    }

    [Fact]
    public void Construction_DoesNotParseTheJson()
    {
        var (source, endpoint) = Create("{ not json");

        source.IsCredentialCreated.ShouldBeFalse();
        endpoint.Requests.ShouldBeEmpty();
    }

    [Fact]
    public void PublicConstructor_IsLazyToo()
    {
        var source = new GoogleFcmAccessTokenSource(Options.Create(new NotificationsOptions()));

        source.IsCredentialCreated.ShouldBeFalse();
    }

    [Fact]
    public async Task FirstSend_BuildsTheCredential_AndExchangesAJwtForAScopedToken()
    {
        var (source, endpoint) = Create(ServiceAccountJson());

        (await source.GetAccessTokenAsync(Ct)).ShouldBe("ya29.token-1");

        source.IsCredentialCreated.ShouldBeTrue();
        var (request, body) = endpoint.Requests.ShouldHaveSingleItem();
        request.RequestUri!.AbsoluteUri.ShouldBe(TokenUri);
        body.ShouldContain("grant_type=urn%3Aietf%3Aparams%3Aoauth%3Agrant-type%3Ajwt-bearer");
        var assertion = Uri.UnescapeDataString(body.Split("assertion=")[1].Split('&')[0]);
        var payload = assertion.Split('.')[1].Replace('-', '+').Replace('_', '/');
        var claims = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=')));
        claims.ShouldContain(GoogleFcmAccessTokenSource.Scope);
        claims.ShouldContain("push@zebda-test.iam.gserviceaccount.com");
    }

    [Fact]
    public async Task TheToken_IsCachedUntilExpiry_EvenUnderConcurrentFirstSends()
    {
        var (source, endpoint) = Create(ServiceAccountJson());

        var tokens = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => source.GetAccessTokenAsync(Ct)));
        var later = await source.GetAccessTokenAsync(Ct);

        tokens.ShouldAllBe(t => t == "ya29.token-1");
        later.ShouldBe("ya29.token-1");
        endpoint.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AnExpiringToken_IsRefreshed()
    {
        // Google.Apis.Auth refreshes a token that expires within its refresh window (minutes), so 30 s is already stale.
        var (source, endpoint) = Create(ServiceAccountJson(), expiresInSeconds: 30);

        (await source.GetAccessTokenAsync(Ct)).ShouldBe("ya29.token-1");
        (await source.GetAccessTokenAsync(Ct)).ShouldBe("ya29.token-2");

        endpoint.Requests.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{ not json")]
    [InlineData("")]
    public async Task AnInvalidCredential_FailsOnFirstUse_NotAtStartUp(string json)
    {
        var (source, endpoint) = Create(json);

        await Should.ThrowAsync<Exception>(() => source.GetAccessTokenAsync(Ct));

        endpoint.Requests.ShouldBeEmpty();
    }

    private sealed class FakeGoogleHttpClientFactory(HttpMessageHandler handler) : Google.Apis.Http.HttpClientFactory
    {
        protected override HttpMessageHandler CreateHandler(Google.Apis.Http.CreateHttpClientArgs args) => handler;
    }
}
