using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zebda.ApiClient;

namespace Zebda.Web.Tests;

/// <summary>AC 20: static SSR, RTL Arabic, no interactive render mode.</summary>
public class WebHostTests
{
    [Fact]
    public async Task Home_RendersStaticRtlArabicPage_WithServerUp()
    {
        await using var factory = CreateFactory(FakeApi.Up());

        var html = await factory.CreateClient().GetStringAsync("/", TestContext.Current.CancellationToken);

        html.ShouldContain("<html lang=\"ar\" dir=\"rtl\">");
        html.ShouldContain("الخادم يعمل");
        html.ShouldNotContain("Blazor:{", Case.Sensitive);
        html.ShouldNotContain("\"type\":\"server\"", Case.Insensitive);
        html.ShouldNotContain("webassembly", Case.Insensitive);
    }

    [Fact]
    public async Task Home_ShowsServerDown_WhenApiFails()
    {
        await using var factory = CreateFactory(FakeApi.Down());

        var html = await factory.CreateClient().GetStringAsync("/", TestContext.Current.CancellationToken);

        html.ShouldContain("تعذّر الاتصال بالخادم");
    }

    [Fact]
    public async Task NoInteractiveRenderModeServices_AreRegistered()
    {
        await using var factory = CreateFactory(FakeApi.Up());

        var circuitServices = factory.Services.GetService<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler>();

        circuitServices.ShouldBeNull();
        var response = await factory.CreateClient().GetAsync("/missing-page", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("الصفحة غير موجودة");
    }

    private static WebApplicationFactory<Program> CreateFactory(IZebdaApiClient api) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ApiClient:BaseUrl", "http://api.test");
            builder.ConfigureTestServices(services => services.AddSingleton(api));
        });
}
