using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC 19: the Admin host renders RTL Arabic HTML with MudBlazor's RTL provider.</summary>
public class AdminHostTests
{
    [Fact]
    public async Task Home_RendersRtlArabicPage_WithServerUp()
    {
        await using var factory = CreateFactory(FakeApi.Up());

        var html = await factory.CreateClient().GetStringAsync("/", TestContext.Current.CancellationToken);

        html.ShouldContain("<html lang=\"ar\" dir=\"rtl\">");
        html.ShouldContain("mud-application-layout-rtl");
        html.ShouldContain("زبدة — لوحة التحكم");
        html.ShouldContain("الخادم يعمل");
    }

    [Fact]
    public async Task Home_ShowsServerDown_WhenApiFails()
    {
        await using var factory = CreateFactory(FakeApi.Down());

        var html = await factory.CreateClient().GetStringAsync("/", TestContext.Current.CancellationToken);

        html.ShouldContain("تعذّر الاتصال بالخادم");
    }

    [Fact]
    public async Task UnknownPage_ShowsArabicNotFound()
    {
        await using var factory = CreateFactory(FakeApi.Up());

        var response = await factory.CreateClient().GetAsync("/missing-page", TestContext.Current.CancellationToken);

        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("الصفحة غير موجودة");
    }

    private static WebApplicationFactory<Program> CreateFactory(IZebdaApiClient api) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ApiClient:BaseUrl", "http://api.test");
            builder.ConfigureTestServices(services => services.AddSingleton(api));
        });
}
