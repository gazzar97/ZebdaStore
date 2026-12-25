using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Serilog.Events;
using Zebda.Api.IntegrationTests.Gamification;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Api.Observability;
using Zebda.Application.Gamification;

namespace Zebda.Api.IntegrationTests.Observability;

/// <summary>P5 B3d AC 10: an invite code is a key to a group, so no log line and no exported span may contain it.</summary>
[Collection(ApiCollection.Name)]
public class InviteCodeRedactionTests(ZebdaApiFactory factory)
{
    private const string Invites = "/api/v1/group-orders/invite/";
    private const string Unknown = "ZZ7M3QX9";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false, "Warning")]
    [InlineData(true, "Warning")]
    [InlineData(false, "Debug")] // somebody looks for a fault: ASP.NET Core then writes the path in more places
    public async Task TheCode_IsInNoLogEvent_AndInNoSpan(bool exported, string level)
    {
        await using var collector = exported ? new Collector() : null;
        var spans = new FinishedSpans();
        var broken = false;
        await using var host = HostWith(spans, collector, level, () => broken);
        var people = await factory.PeopleAsync(2);
        var code = (await factory.OpenGroupAsync(people[0], await (await factory.SuperAdminClientAsync()).CampaignInAsync("Active"))).InviteCode;
        var client = host.SameUser(factory.ClientOf(people[1]));
        var logged = factory.Logs.Events.Count;
        var expected = new List<string>();
        async Task CallAsync(int status, string method, string path)
        {
            var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Ct);
            ((int)response.StatusCode).ShouldBe(status, $"{method} {path}");
            expected.Add(path.Replace(code, "{code}", StringComparison.OrdinalIgnoreCase).Replace(Unknown, "{code}", StringComparison.Ordinal));
        }

        await CallAsync(200, "GET", Invites + code);
        await CallAsync(404, "GET", Invites + Unknown);
        await CallAsync(404, "POST", $"{Invites}{Unknown}/join");
        await CallAsync(200, "POST", $"{Invites}{code}/join");
        await CallAsync(409, "POST", $"{Invites}{code}/join");
        await CallAsync(405, "DELETE", Invites + code);
        await CallAsync(405, "GET", $"{Invites}{code}/join");
        await CallAsync(404, "GET", $"{Invites}{code}/members");
        await CallAsync(200, "GET", $"/API/v1/Group-Orders/INVITE/{code.ToLowerInvariant()}");
        await CallAsync(404, "GET", $"{Invites}/{code}");
        await CallAsync(200, "GET", $"{Invites}{code}/");
        broken = true;
        await CallAsync(500, "GET", Invites + code);
        await CallAsync(500, "POST", $"{Invites}{code}/join");
        await CallAsync(200, "GET", "/api/v1/ping");

        (await RequestsAsync(logged, expected.Count)).Select(PathOf).ShouldBe(expected);
        var failures = factory.Logs.Events.Skip(logged).Where(e => e.Exception is not null).ToList();
        failures.Select(PathOf).Distinct().ShouldBe([Invites + "{code}", Invites + "{code}/join"], ignoreOrder: true);
        ShouldHideTheCode(host, logged, spans, collector, code, Unknown);
        spans.All.Select(s => s.GetTagItem("url.path")).OfType<string>().ShouldBe(expected);
    }

    /// <summary>Only what stands behind the invite is replaced.</summary>
    [Theory]
    [InlineData("/api/v1/group-orders/invite/", "/api/v1/group-orders/invite/")]
    [InlineData("/api/v1/group-orders/invite", "/api/v1/group-orders/invite")]
    [InlineData("/api/v1/group-orders/invited/K7M3QX9P", "/api/v1/group-orders/invited/K7M3QX9P")]
    [InlineData("/api/v1/group-orders/0197f000-0000-7000-8000-000000000001/leave", "/api/v1/group-orders/0197f000-0000-7000-8000-000000000001/leave")]
    [InlineData("/api/v1/group-orders//invite///K7M3QX9P//join", "/api/v1/group-orders//invite///{code}//join")]
    [InlineData("/api/v1/group-orders/invite/K7M3 QX9P/join", "/api/v1/group-orders/invite/{code}/join")]
    [InlineData("", "")]
    public void AnyOtherPath_Stays(string path, string expected) => InviteCodePath.Redact(path).ShouldBe(expected);

    private static string PathOf(LogEvent entry) => ((ScalarValue)entry.Properties["RequestPath"]).Value!.ToString()!;

    private WebApplicationFactory<Program> HostWith(FinishedSpans spans, Collector? collector, string level, Func<bool> isBroken) => factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("Serilog:MinimumLevel:Override:Microsoft.AspNetCore", level);
        if (collector is not null)
        {
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", collector.Address);
            builder.UseSetting("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf");
        }

        builder.ConfigureTestServices(services =>
        {
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(spans));
            services.Decorate<IGroupViewReader>((_, inner) => isBroken() ? throw new InvalidOperationException("broken") : inner);
            services.Decorate<IGroupOrderRepository>((_, inner) => isBroken() ? throw new InvalidOperationException("broken") : inner);
        });
    });

    /// <summary>The request log lines; each is written just after its answer.</summary>
    private async Task<List<LogEvent>> RequestsAsync(int logged, int count)
    {
        for (var attempt = 0; ; attempt++)
        {
            var events = factory.Logs.Events.Skip(logged).Where(e => e.MessageTemplate.Text.StartsWith("HTTP", StringComparison.Ordinal)).ToList();
            if (events.Count >= count || attempt == 100)
            {
                return events;
            }

            await Task.Delay(50, Ct);
        }
    }

    private void ShouldHideTheCode(WebApplicationFactory<Program> host, int logged, FinishedSpans spans, Collector? collector, params string[] codes)
    {
        var texts = factory.Logs.Events.Skip(logged).Select(Everything).ToList();
        texts.ShouldNotBeEmpty();
        host.Services.GetRequiredService<TracerProvider>().ForceFlush().ShouldBeTrue();
        spans.All.ShouldNotBeEmpty();
        texts.AddRange(spans.All.Select(Everything));
        if (collector is not null)
        {
            collector.Bodies.ShouldNotBeEmpty();
            collector.Bodies.ShouldContain(b => b.Contains(Invites + "{code}", StringComparison.Ordinal));
            texts.AddRange(collector.Bodies);
        }

        foreach (var code in codes)
        {
            texts.Where(t => t.Contains(code, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
        }
    }

    private static string Everything(LogEvent entry) =>
        string.Join(' ', entry.Properties.Select(p => $"{p.Key}={p.Value}").Prepend(entry.RenderMessage(CultureInfo.InvariantCulture)).Append(entry.Exception?.ToString()));

    private static string Everything(Activity span) => string.Join(
        ' ',
        span.TagObjects.Concat(span.Events.SelectMany(e => e.Tags)).Select(t => $"{t.Key}={t.Value}")
            .Concat(span.Events.Select(e => e.Name)).Concat(span.Baggage.Select(b => $"{b.Key}={b.Value}")).Append(span.DisplayName).Append(span.OperationName).Append(span.StatusDescription));

    /// <summary>The spans as an exporter gets them.</summary>
    private sealed class FinishedSpans : BaseProcessor<Activity>
    {
        public ConcurrentQueue<Activity> All { get; } = new();

        public override void OnEnd(Activity data) => All.Enqueue(data);
    }

    /// <summary>An OTLP endpoint: protobuf keeps texts readable, so what really leaves the process can be searched.</summary>
    private sealed class Collector : IAsyncDisposable
    {
        private readonly HttpListener _listener;
        private readonly Task _loop;

        public Collector()
        {
            using var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            Address = $"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}/";
            probe.Stop();
            _listener = new HttpListener { Prefixes = { Address } };
            _listener.Start();
            _loop = Task.Run(ReceiveAsync);
        }

        public string Address { get; }

        public ConcurrentQueue<string> Bodies { get; } = new();

        public async ValueTask DisposeAsync()
        {
            _listener.Stop();
            await _loop;
            _listener.Close();
        }

        private async Task ReceiveAsync()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync();
                }
                catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
                {
                    return;
                }

                using var body = new MemoryStream();
                await context.Request.InputStream.CopyToAsync(body);
                Bodies.Enqueue(Encoding.UTF8.GetString(body.ToArray()));
                context.Response.Close();
            }
        }
    }
}
