using System.Net;
using System.Text;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>P5 A4b rules 6 and 7: which answers settle a request with an <c>Idempotency-Key</c>, and when the key is kept.</summary>
public sealed class IdempotentSubmissionTests : ComponentTestBase
{
    private const string InProgress = "common.idempotency_in_progress";

    private readonly List<(Guid Key, int Request)> _sent = [];
    private readonly IdempotentSubmission<bool> _submission;

    public IdempotentSubmissionTests() => _submission = new IdempotentSubmission<bool>(Services.GetRequiredService<ApiCaller>());

    private Task<ApiCall<bool>?> SendAsync(int request, params Func<bool>[] answers)
    {
        var next = 0;
        return _submission.SendAsync((_, key, _) =>
        {
            _sent.Add((key, request));
            return Task.FromResult(answers[next++]());
        });
    }

    private static Func<bool> Answer(int status, string code) => () => throw FakeApi.Problem(status, code, "عنوان");

    private static bool NoAnswer() => throw new HttpRequestException("connection reset");

    [Theory]
    [InlineData(400, "common.validation_failed")]
    [InlineData(401, "common.unauthorized")]
    [InlineData(403, "common.forbidden")]
    [InlineData(404, "common.not_found")]
    [InlineData(409, "rewards.insufficient_balance")]
    [InlineData(422, "common.idempotency_key_reused")]
    [InlineData(429, "common.rate_limited")]
    public async Task ADefiniteAnswer_MeansANewKeyForTheNextSubmission(int status, string code)
    {
        var result = await SendAsync(1, Answer(status, code));

        (result!.Ok, result.ResultUnknown, _submission.Locked).ShouldBe((false, false, false));
        (await _submission.RetryAsync()).ShouldBeNull();
        (await SendAsync(2, () => true))!.Ok.ShouldBeTrue();
        _sent.Select(s => s.Request).ShouldBe([1, 2]);
        _sent[0].Key.ShouldNotBe(_sent[1].Key);
        _sent.ShouldNotContain(s => s.Key == Guid.Empty);
    }

    [Theory]
    [InlineData(500, "common.unexpected")]
    [InlineData(503, "common.unavailable")]
    [InlineData(409, InProgress)]
    public async Task AnUnknownResult_CanOnlyBeRepeated_WithTheSameKeyAndRequest(int status, string code)
    {
        (await SendAsync(1, Answer(status, code), () => true))!.ResultUnknown.ShouldBeTrue();

        (_submission.ResultUnknown, _submission.Locked).ShouldBe((true, true));
        (await SendAsync(2, () => true)).ShouldBeNull();
        (await _submission.RetryAsync())!.Ok.ShouldBeTrue();

        _sent.ShouldBe([_sent[0], _sent[0]]);
        _sent[0].Request.ShouldBe(1);
        _submission.Locked.ShouldBeFalse();
    }

    /// <summary>A 401, 403, 404 or 429 on the repeat comes before the key is looked at: the first request may still have been applied.</summary>
    [Theory]
    [InlineData(400, "common.validation_failed", false)]
    [InlineData(409, "rewards.insufficient_balance", false)]
    [InlineData(422, "common.idempotency_key_reused", false)]
    [InlineData(409, InProgress, true)]
    [InlineData(401, "common.unauthorized", true)]
    [InlineData(403, "common.forbidden", true)]
    [InlineData(404, "common.not_found", true)]
    [InlineData(429, "common.rate_limited", true)]
    [InlineData(500, "common.unexpected", true)]
    public async Task AfterAnUnknownResult_OnlyAnAnswerAboutTheKeySettlesIt(int status, string code, bool stillUnknown)
    {
        await SendAsync(1, NoAnswer, Answer(status, code), () => true);

        (await _submission.RetryAsync())!.Ok.ShouldBeFalse();

        _submission.ResultUnknown.ShouldBe(stillUnknown);
        if (stillUnknown)
        {
            (await _submission.RetryAsync())!.Ok.ShouldBeTrue();
        }
        else
        {
            await SendAsync(2, () => true);
        }

        (_sent[^1].Key == _sent[0].Key).ShouldBe(stillUnknown);
    }

    [Fact]
    public async Task WhileSending_NothingElseIsSent()
    {
        var answer = new TaskCompletionSource<bool>();
        var calls = 0;
        Task<bool> Call(IZebdaApiClient api, Guid key, CancellationToken cancellationToken)
        {
            calls++;
            return answer.Task;
        }

        var first = _submission.SendAsync(Call);
        (_submission.Sending, _submission.Locked, _submission.ResultUnknown).ShouldBe((true, true, false));
        ShouldIgnore(_submission.SendAsync(Call));
        ShouldIgnore(_submission.RetryAsync());
        answer.SetException(new HttpRequestException());
        await first;

        answer = new TaskCompletionSource<bool>();
        var retry = _submission.RetryAsync();
        (_submission.Sending, _submission.ResultUnknown).ShouldBe((true, true));
        ShouldIgnore(_submission.RetryAsync());
        answer.SetResult(true);

        (await retry)!.Ok.ShouldBeTrue();
        calls.ShouldBe(2);

        // Not awaited: a request that was sent after all would never answer.
        static void ShouldIgnore(Task<ApiCall<bool>?> second)
        {
            second.IsCompletedSuccessfully.ShouldBeTrue();
            second.Result.ShouldBeNull();
        }
    }

    /// <summary>The real generated client over HTTP: what each kind of answer becomes.</summary>
    [Theory]
    [InlineData("refused", true, ApiCaller.ConnectionError)]
    [InlineData("timeout", true, ApiCaller.ConnectionError)]
    [InlineData("broken body", true, null)]
    [InlineData("201 without a readable body", true, ApiCaller.GenericError)]
    [InlineData("409 without a readable body", true, ApiCaller.GenericError)]
    [InlineData("502 from a proxy", true, ApiCaller.GenericError)]
    [InlineData("408", true, ApiCaller.GenericError)]
    [InlineData("413 from a proxy", false, ApiCaller.GenericError)]
    [InlineData("409", false, "رصيد العميل لا يكفي لهذا الخصم")]
    public async Task ApiCaller_KnowsWhetherTheResultIsKnown(string answer, bool unknown, string? error)
    {
        using var http = new HttpClient(new StubHandler(answer)) { BaseAddress = new Uri("http://api.test/"), Timeout = TimeSpan.FromMilliseconds(answer == "timeout" ? 50 : 30_000) };
        var caller = new ApiCaller(new ZebdaApiClient(http), Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>(), Services.GetRequiredService<ISnackbar>());

        var result = await caller.CallAsync((api, ct) => api.AdminAdjustCustomerRewardsAsync(Guid.NewGuid(), Guid.NewGuid(), new AdjustRewardsRequest { Amount = 1, Reason = "سبب" }, ct), cancellationToken: Xunit.TestContext.Current.CancellationToken);

        (result.Ok, result.ResultUnknown).ShouldBe((false, unknown));
        result.Error.ShouldNotBeNullOrEmpty();
        if (error is not null)
        {
            result.Error.ShouldBe(error);
        }

        Services.GetRequiredService<ISnackbar>().ShownSnackbars.ShouldHaveSingleItem().Message.ShouldBe(result.Error);
    }

    [Fact]
    public async Task ACancellationByTheCaller_IsNotAConnectionError()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => Services.GetRequiredService<ApiCaller>()
            .CallAsync<bool>((_, ct) => Task.FromCanceled<bool>(ct), cancellationToken: cancelled.Token));
    }

    private sealed class StubHandler(string answer) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            switch (answer)
            {
                case "refused":
                    throw new HttpRequestException("connection refused");
                case "timeout":
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                    break;
                case "broken body":
                    return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StreamContent(new BrokenStream()) };
            }

            return answer switch
            {
                "201 without a readable body" => Text(HttpStatusCode.Created, "{\"id\":"),
                "409 without a readable body" => Text(HttpStatusCode.Conflict, "{\"code\":\"common.idemp"),
                "502 from a proxy" => Text(HttpStatusCode.BadGateway, "<html>Bad gateway</html>"),
                "408" => Text(HttpStatusCode.RequestTimeout, string.Empty),
                "413 from a proxy" => Text(HttpStatusCode.RequestEntityTooLarge, "<html>Too large</html>"),
                _ => Text(HttpStatusCode.Conflict, """{"type":"https://zebda.example/errors/rewards.insufficient_balance","title":"رصيد العميل لا يكفي لهذا الخصم","status":409,"code":"rewards.insufficient_balance"}"""),
            };
        }

        private static HttpResponseMessage Text(HttpStatusCode status, string body) => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    /// <summary>The connection breaks after the response headers.</summary>
    private sealed class BrokenStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("connection reset");

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => throw new IOException("connection reset");

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => throw new IOException("connection reset");
    }
}
