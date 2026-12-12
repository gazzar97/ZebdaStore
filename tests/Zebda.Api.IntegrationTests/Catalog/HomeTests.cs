using System.Net;
using Microsoft.AspNetCore.Hosting;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 5 and 11: <c>GET /home</c> sections.</summary>
[Collection(ApiCollection.Name)]
public class HomeTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sections_AreCappedBySectionSize_NewestFirst()
    {
        await using var small = factory.WithWebHostBuilder(b => b.UseSetting("Catalog:Home:SectionSize", "2"));
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        await admin.PublishProductAsync(category, salePrice: 4000);
        var (second, _) = await admin.PublishProductAsync(category, salePrice: 4000);
        var (third, _) = await admin.PublishProductAsync(category, salePrice: 4000);

        var home = await (await small.CreateClient().GetAsync("/api/v1/home", Ct)).JsonAsync();

        home.GetProperty("newest").EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ShouldBe([third, second]);
        home.GetProperty("onSale").GetArrayLength().ShouldBe(2);
        home.GetProperty("onSale").EnumerateArray().ShouldAllBe(p => p.GetProperty("fromSalePrice").GetInt64() > 0);
        var categories = home.GetProperty("categories").EnumerateArray().ToList();
        categories.ShouldAllBe(c => c.GetProperty("depth").GetInt32() == 1);
        categories.Select(c => c.GetProperty("id").GetGuid()).ShouldContain(category);
        home.TryGetProperty("campaigns", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task EmptyCatalog_ReturnsEmptySections()
    {
        var connection = await factory.CreateDatabaseAsync("zebda_home_empty");
        await using var empty = factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Zebda", connection));

        var response = await empty.CreateClient().GetAsync("/api/v1/home", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var raw = await response.Content.ReadAsStringAsync(Ct);
        raw.ShouldBe("""{"categories":[],"onSale":[],"newest":[]}""");
    }
}
