using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>TestServer has no peer address: take it from <c>X-Test-Client-Ip</c> (default 127.0.0.1) so per-IP limits and audit IPs work.</summary>
public sealed class TestClientIpStartupFilter : IStartupFilter
{
    public const string HeaderName = "X-Test-Client-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            var header = context.Request.Headers[HeaderName].ToString();
            context.Connection.RemoteIpAddress = IPAddress.TryParse(header, out var ip) ? ip : IPAddress.Loopback;
            return nextMiddleware(context);
        });
        next(app);
    };
}
