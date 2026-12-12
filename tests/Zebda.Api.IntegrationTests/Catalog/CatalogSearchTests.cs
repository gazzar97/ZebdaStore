using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;
using static Zebda.Api.IntegrationTests.Infrastructure.CatalogTestHelpers;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 9: Arabic normalisation, token AND filter, escaping and relevance.</summary>
[Collection(ApiCollection.Name)]
public class CatalogSearchTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Search_NormalisesArabic_AndMatchesEveryToken()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (cheese, _) = await admin.PublishProductAsync(category, "جبنة بيضاء");
        var (ahmed, _) = await admin.PublishProductAsync(category, "عسل أحمد");
        var (tea, _) = await admin.PublishProductAsync(category, "شاي العروسة");
        var (percent, _) = await admin.PublishProductAsync(category, "خصم 100");

        Task<List<Guid>> Search(string q) => factory.PublicProductIdsAsync($"categoryId={category}&q={Q(q)}");

        (await Search("جبنه")).ShouldBe([cheese]);
        (await Search("احمد")).ShouldBe([ahmed]);
        (await Search("بيضاء جبن")).ShouldBe([cheese]);
        (await Search("جبنة حمراء")).ShouldBeEmpty();
        (await Search("شاى")).ShouldBe([tea]);
        (await Search("%")).ShouldBeEmpty();
        (await Search("_")).ShouldBeEmpty();
        (await Search("ـ")).ShouldBe([cheese, ahmed, tea, percent], ignoreOrder: true);
    }

    [Fact]
    public async Task Relevance_IsTheDefaultWithText_ExactNameFirst()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (longName, _) = await admin.PublishProductAsync(category, "علبة هدايا كبيرة مع مربى فراولة");
        var (exact, _) = await admin.PublishProductAsync(category, "فراولة");

        (await factory.PublicProductIdsAsync($"categoryId={category}&q={Q("فراولة")}")).ShouldBe([exact, longName]);
        (await factory.PublicProductIdsAsync($"categoryId={category}&q={Q("فراولة")}&sort=Newest")).ShouldBe([exact, longName]);
        (await factory.PublicProductIdsAsync($"categoryId={category}&q={Q("فراولة")}&sort=Relevance")).ShouldBe([exact, longName]);
    }

    [Fact]
    public async Task TooLongQuery_IsRejected()
    {
        var body = await (await factory.Client().GetAsync("/api/v1/products?q=" + new string('a', 101), Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");

        body.GetProperty("errors").TryGetProperty("q", out _).ShouldBeTrue();
    }
}
