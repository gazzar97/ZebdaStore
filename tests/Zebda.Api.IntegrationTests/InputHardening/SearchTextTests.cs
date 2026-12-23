using System.Net;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Common.Validation;

namespace Zebda.Api.IntegrationTests.InputHardening;

/// <summary>P5 B1b, AC 9: U+0000 in <c>q</c> is a 400 on the field (06 §1); PostgreSQL refuses it, which gave a 500.</summary>
[Collection(ApiCollection.Name)]
public class SearchTextTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/api/v1/products")]
    [InlineData("/api/v1/admin/products")]
    [InlineData("/api/v1/admin/orders")]
    [InlineData("/api/v1/admin/customers")]
    [InlineData("/api/v1/admin/admin-users")]
    [InlineData("/api/v1/admin/promotions")]
    [InlineData("/api/v1/admin/promo-codes")]
    public async Task ANullCharacter_Is400_AndOtherTextStillWorks(string url)
    {
        var client = url == "/api/v1/products" ? factory.Client() : await factory.SuperAdminClientAsync();

        var problem = await (await client.GetAsync($"{url}?q=a%00b", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        var errors = problem.GetProperty("errors").EnumerateObject().ShouldHaveSingleItem();
        errors.Name.ShouldBe("q");
        errors.Value.EnumerateArray().Select(e => e.GetString()).ShouldBe([FreeTextRules.InvalidCharacter]);

        var all = await TotalAsync("");
        (await TotalAsync("?q=")).ShouldBe(all);
        (await TotalAsync("?q=%20%20")).ShouldBe(all);
        (await TotalAsync("?q=" + CatalogTestHelpers.Q("نص عربي لا يوجد"))).ShouldBe(0);

        async Task<long> TotalAsync(string query)
        {
            var response = await client.GetAsync(url + query, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
            return (await response.JsonAsync()).Long("totalCount");
        }
    }
}
