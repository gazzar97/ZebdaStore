using System.Net;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Auth;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>D-032 token handling: single-flight refresh and session expiry.</summary>
public sealed class AdminAuthHandlerTests
{
    private const string SessionId = "session-1";
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    private readonly InMemoryAdminSessionStore _store = new(new FixedTime(Now));
    private readonly IAdminTokenRefresher _refresher = Substitute.For<IAdminTokenRefresher>();
    private readonly ICurrentAdminSession _current = Substitute.For<ICurrentAdminSession>();
    private readonly RecordingHandler _inner = new();

    public AdminAuthHandlerTests() => _current.GetSessionIdAsync().Returns(SessionId);

    private HttpMessageInvoker Invoker() =>
        new(new AdminAuthHandler(_current, _store, _refresher, new FixedTime(Now)) { InnerHandler = _inner });

    private void GivenSession(TimeSpan accessLeft) =>
        _store.Set(new AdminSession(SessionId, Guid.NewGuid(), "old-access", Now + accessLeft, "old-refresh", Now.AddMinutes(30)));

    private static Task<HttpResponseMessage> Send(HttpMessageInvoker invoker, string path = "/api/v1/admin/users") =>
        invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://api" + path), TestContext.Current.CancellationToken);

    [Fact]
    public async Task ValidToken_IsAttached_WithoutRefresh()
    {
        GivenSession(TimeSpan.FromMinutes(10));

        await Send(Invoker());

        _inner.Tokens.ShouldBe(["old-access"]);
        await _refresher.DidNotReceive().RefreshAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConcurrentCalls_WithExpiringToken_RefreshOnce()
    {
        GivenSession(TimeSpan.FromSeconds(30));
        var release = new TaskCompletionSource();
        _refresher.RefreshAsync("old-refresh", Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            await release.Task;
            var response = FakeApi.Auth();
            response.AccessToken = "new-access";
            response.AccessTokenExpiresAt = Now.AddMinutes(15);
            response.RefreshToken = "new-refresh";
            return response;
        });
        var invoker = Invoker();

        var calls = Enumerable.Range(0, 5).Select(_ => Send(invoker)).ToList();
        release.SetResult();
        await Task.WhenAll(calls);

        await _refresher.Received(1).RefreshAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _inner.Tokens.ShouldAllBe(t => t == "new-access");
        _store.Get(SessionId)!.RefreshToken.ShouldBe("new-refresh");
    }

    [Fact]
    public async Task RefusedRefresh_RemovesSession_AndThrowsSessionExpired()
    {
        GivenSession(TimeSpan.Zero);
        _refresher.RefreshAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(401, "auth.refresh_token_invalid", "انتهت الجلسة"));

        await Should.ThrowAsync<AdminSessionExpiredException>(() => Send(Invoker()));

        _store.Get(SessionId).ShouldBeNull();
        _inner.Tokens.ShouldBeEmpty();
    }

    [Fact]
    public async Task MissingSession_ThrowsSessionExpired()
    {
        await Should.ThrowAsync<AdminSessionExpiredException>(() => Send(Invoker()));
    }

    [Fact]
    public async Task LoginCall_PassesThroughWithoutToken()
    {
        await Send(Invoker(), "/api/v1/admin/auth/login");

        _inner.Tokens.ShouldBe([null]);
    }

    [Fact]
    public async Task AnonymousRequest_PassesThrough()
    {
        _current.GetSessionIdAsync().Returns((string?)null);

        await Send(Invoker());

        _inner.Tokens.ShouldBe([null]);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly List<string?> _tokens = [];

        public IReadOnlyList<string?> Tokens
        {
            get
            {
                lock (_tokens)
                {
                    return _tokens.ToList();
                }
            }
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (_tokens)
            {
                _tokens.Add(request.Headers.Authorization?.Parameter);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
