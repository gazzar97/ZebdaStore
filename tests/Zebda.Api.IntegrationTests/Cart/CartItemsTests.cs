using System.Net;
using System.Net.Http.Json;
using System.Text;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Cart;

/// <summary>P3 AC 5: cart writes — validation, availability checks on increase only, the 50-line limit under the row lock.</summary>
[Collection(ApiCollection.Name)]
public class CartItemsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Admin, Guid CategoryId)> CatalogAsync()
    {
        var admin = await factory.SuperAdminClientAsync();
        return (admin, await admin.CreateCategoryIdAsync());
    }

    [Fact]
    public async Task NewLine_IsShownByGetCart()
    {
        var (admin, category) = await CatalogAsync();
        var (productId, variantId) = await admin.PublishProductAsync(category, price: 3500, stock: 10);
        var customer = await factory.CustomerClientAsync();

        await customer.SetItemOkAsync(variantId, 2);

        var cart = await customer.GetCartAsync();
        var line = cart.GetProperty("lines").EnumerateArray().Single();
        line.GetProperty("variantId").GetGuid().ShouldBe(variantId);
        line.GetProperty("productId").GetGuid().ShouldBe(productId);
        line.GetProperty("quantity").GetInt32().ShouldBe(2);
        line.Long("lineSubtotal").ShouldBe(7000);
        line.GetProperty("availability").GetString().ShouldBe("Available");
        line.GetProperty("issue").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        cart.Long("subtotal").ShouldBe(7000);
    }

    [Theory]
    [InlineData("{\"quantity\":0}")]
    [InlineData("{\"quantity\":1000}")]
    [InlineData("{}")]
    [InlineData("")]
    public async Task InvalidQuantity_Returns400Quantity(string body)
    {
        var customer = await factory.CustomerClientAsync();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await customer.PutAsync($"/api/v1/cart/items/{Guid.NewGuid()}", content, Ct);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").TryGetProperty("quantity", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task UnknownVariant_Returns404()
    {
        var customer = await factory.CustomerClientAsync();

        var response = await customer.SetItemAsync(Guid.NewGuid(), 1);

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task InactiveVariantProductOrCategory_IsUnavailableOnAdd()
    {
        var (admin, category) = await CatalogAsync();
        var customer = await factory.CustomerClientAsync();

        var (_, inactiveVariant) = await admin.PublishProductAsync(category);
        (await admin.PostAsync($"/api/v1/admin/variants/{inactiveVariant}/deactivate", null, Ct)).IsSuccessStatusCode.ShouldBeTrue();
        await (await customer.SetItemAsync(inactiveVariant, 1)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "cart.item_unavailable");

        var draftProduct = await admin.CreateProductAsync(category);
        var draftVariant = await admin.CreateVariantAsync(draftProduct, stock: 5);
        await (await customer.SetItemAsync(draftVariant, 1)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "cart.item_unavailable");

        var hidden = await admin.CreateCategoryIdAsync();
        var (_, hiddenVariant) = await admin.PublishProductAsync(hidden);
        (await admin.PostAsync($"/api/v1/admin/categories/{hidden}/deactivate", null, Ct)).IsSuccessStatusCode.ShouldBeTrue();
        await (await customer.SetItemAsync(hiddenVariant, 1)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "cart.item_unavailable");
    }

    [Fact]
    public async Task MaxPerOrderAndStock_AreCheckedOnIncrease_WithoutRevealingStock()
    {
        var (admin, category) = await CatalogAsync();
        var productId = await admin.CreateProductAsync(category);
        var created = await admin.PostVariantAsync(productId, maxPerOrder: 3);
        var variantId = (await created.JsonAsync()).GetProperty("id").GetGuid();
        (await admin.AdjustStockAsync(variantId, 7, "Restock")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await admin.ActivateProductAsync(productId);
        var customer = await factory.CustomerClientAsync();

        await (await customer.SetItemAsync(variantId, 4)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "cart.max_per_order_exceeded");

        var limitless = await admin.CreateVariantAsync(productId, stock: 7);
        var outOfStock = await customer.SetItemAsync(limitless, 8);
        var problem = await outOfStock.ShouldBeProblemAsync(HttpStatusCode.Conflict, "cart.item_out_of_stock");
        problem.EnumerateObject().Select(p => p.Name).ShouldBe(["type", "title", "status", "code", "traceId"], ignoreOrder: true);
        problem.GetProperty("title").GetString()!.Any(char.IsDigit).ShouldBeFalse();
    }

    [Fact]
    public async Task LoweringOrKeepingAProblemLine_AlwaysSucceeds()
    {
        var (admin, category) = await CatalogAsync();
        var (_, variantId) = await admin.PublishProductAsync(category, stock: 10);
        var customer = await factory.CustomerClientAsync();
        await customer.SetItemOkAsync(variantId, 5);

        (await admin.AdjustStockAsync(variantId, -10, "Damaged")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.PostAsync($"/api/v1/admin/variants/{variantId}/deactivate", null, Ct)).IsSuccessStatusCode.ShouldBeTrue();

        await customer.SetItemOkAsync(variantId, 5);
        await customer.SetItemOkAsync(variantId, 2);
        await (await customer.SetItemAsync(variantId, 3)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "cart.item_unavailable");

        var line = (await customer.GetCartAsync()).GetProperty("lines").EnumerateArray().Single();
        line.GetProperty("quantity").GetInt32().ShouldBe(2);
        line.GetProperty("availability").GetString().ShouldBe("Unavailable");
        line.GetProperty("issue").GetProperty("code").GetString().ShouldBe("cart.item_unavailable");
    }

    [Fact]
    public async Task FiftyFirstLine_IsRejected_ButExistingLinesCanChange()
    {
        var (admin, category) = await CatalogAsync();
        var customer = await factory.CustomerClientAsync();
        var variants = await SeedCartAsync(admin, category, customer, 50);

        var (_, extra) = await admin.PublishProductAsync(category);
        await (await customer.SetItemAsync(extra, 1)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "cart.line_limit_reached");
        await customer.SetItemOkAsync(variants[0], 2);
    }

    [Fact]
    public async Task TenParallelNewLines_OnFortyFiveLines_ExactlyFiveSucceed()
    {
        var (admin, category) = await CatalogAsync();
        var customer = await factory.CustomerClientAsync();
        var seeded = await SeedCartAsync(admin, category, customer, 45);
        var newVariants = new List<Guid>();
        for (var i = 0; i < 10; i++)
        {
            newVariants.Add((await admin.PublishProductAsync(category)).VariantId);
        }

        var responses = await Task.WhenAll(newVariants.Select(v => customer.SetItemAsync(v, 1)));

        responses.Count(r => r.StatusCode == HttpStatusCode.NoContent).ShouldBe(5);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(5);
        var count = await factory.QueryAsync(
            $"SELECT count(*)::int FROM cart.cart_items WHERE cart_id = (SELECT cart_id FROM cart.cart_items WHERE variant_id = '{seeded[0]}')",
            r => r.GetInt32(0));
        count.Single().ShouldBe(50);
    }

    [Fact]
    public async Task Deletes_AreIdempotent()
    {
        var (admin, category) = await CatalogAsync();
        var (_, variantId) = await admin.PublishProductAsync(category);
        var customer = await factory.CustomerClientAsync();

        (await customer.DeleteAsync($"/api/v1/cart/items/{variantId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await customer.DeleteAsync("/api/v1/cart", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await customer.SetItemOkAsync(variantId, 1);
        (await customer.DeleteAsync($"/api/v1/cart/items/{variantId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await customer.GetCartAsync()).GetProperty("lines").GetArrayLength().ShouldBe(0);

        await customer.SetItemOkAsync(variantId, 1);
        (await customer.DeleteAsync("/api/v1/cart", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await customer.DeleteAsync("/api/v1/cart", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await customer.GetCartAsync()).GetProperty("lines").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Cart_IsSharedByTheCustomersDevices_AndPrivateToThem()
    {
        var (admin, category) = await CatalogAsync();
        var (_, variantId) = await admin.PublishProductAsync(category);
        var session = await factory.SignInCompleteCustomerAsync();
        var first = factory.Client(session.AccessToken);
        await first.SetItemOkAsync(variantId, 3);

        var other = await factory.CustomerClientAsync();
        (await other.GetCartAsync()).GetProperty("lines").GetArrayLength().ShouldBe(0);
        var second = factory.Client(session.AccessToken);
        (await second.GetCartAsync()).GetProperty("lines").EnumerateArray().Single().GetProperty("quantity").GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task Anonymous_Gets401_IncompleteProfile_Gets403()
    {
        (await factory.Client().GetAsync("/api/v1/cart", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var incomplete = await factory.SignInCustomerAsync();
        var response = await factory.Client(incomplete.AccessToken).PutAsJsonAsync($"/api/v1/cart/items/{Guid.NewGuid()}", new { quantity = 1 }, Ct);
        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "profile.incomplete");
    }

    /// <summary>
    /// A cart with <paramref name="lines"/> lines: one through the API, the rest inserted directly with variant ids unknown
    /// to Catalog (setup only; the quote skips them, the line limit counts them).
    /// </summary>
    private async Task<List<Guid>> SeedCartAsync(HttpClient admin, Guid category, HttpClient customer, int lines)
    {
        var (_, first) = await admin.PublishProductAsync(category);
        await customer.SetItemOkAsync(first, 1);
        var variants = new List<Guid> { first };
        var cartId = (await factory.QueryAsync(
            $"SELECT cart_id FROM cart.cart_items WHERE variant_id = '{first}'", r => r.GetGuid(0))).Single();
        var sql = new StringBuilder();
        for (var i = 1; i < lines; i++)
        {
            var variant = Guid.CreateVersion7();
            variants.Add(variant);
            sql.Append($"INSERT INTO cart.cart_items VALUES ('{cartId}', '{variant}', 1, now(), now());");
        }

        await factory.ExecuteAsync(sql.ToString());
        return variants;
    }
}
