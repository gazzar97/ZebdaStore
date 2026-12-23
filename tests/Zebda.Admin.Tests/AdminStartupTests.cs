using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Zebda.Admin.Components.Shared;

namespace Zebda.Admin.Tests;

/// <summary>P5 A4b rule 10: without Cairo tz data only Development starts.</summary>
public sealed class AdminStartupTests
{
    private readonly WarningCounter _logger = new();

    private void Check(string environment, bool found)
    {
        var host = Substitute.For<IHostEnvironment>();
        host.EnvironmentName.Returns(environment);
        AdminStartupLog.CheckCairoTimeZone(_logger, host, found);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    public void MissingZone_OutsideDevelopment_StopsTheHost_AndNamesTheFix(string environment)
    {
        var message = Should.Throw<InvalidOperationException>(() => Check(environment, found: false)).Message;

        message.ShouldContain("Africa/Cairo");
        message.ShouldContain("tzdata");
    }

    [Fact]
    public void MissingZone_InDevelopment_Warns()
    {
        Check("Development", found: false);

        _logger.Warnings.ShouldBe(1);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void ExistingZone_StartsWithoutAWarning(string environment)
    {
        Check(environment, found: true);

        _logger.Warnings.ShouldBe(0);
    }

    /// <summary>P5 A5: the host really makes the check, with the registered result.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheHost_StopsAtTheStart_WhenTheZoneIsMissing(bool found)
    {
        await using var app = new AdminAppFactory();
        await using var host = app.WithWebHostBuilder(b => b.ConfigureTestServices(services => services.AddSingleton(new CairoTimeZone(found))));

        if (found)
        {
            host.CreateClient().ShouldNotBeNull();
        }
        else
        {
            Should.Throw<InvalidOperationException>(() => host.CreateClient()).Message.ShouldBe(AdminStartupLog.CairoMissing);
        }
    }

    [Fact]
    public void TheHost_ChecksThisMachine_ByDefault()
    {
        using var app = new AdminAppFactory();

        app.Services.GetRequiredService<CairoTimeZone>().Found.ShouldBe(AdminFormat.CairoTimeZoneFound);
    }

    private sealed class WarningCounter : ILogger
    {
        public int Warnings { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Warnings += logLevel == LogLevel.Warning ? 1 : 0;
    }
}
