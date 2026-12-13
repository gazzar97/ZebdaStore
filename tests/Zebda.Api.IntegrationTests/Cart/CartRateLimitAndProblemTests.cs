using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Hosting;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Cart;
using Zebda.Domain.Common;
using Zebda.Domain.Pricing;

namespace Zebda.Api.IntegrationTests.Cart;

/// <summary>P3 AC 15 (per-customer <c>cart-quote</c> limit) and AC 16 (cart/pricing Problem Details of 06 §1.1).</summary>
[Collection(ApiCollection.Name)]
public class CartRateLimitAndProblemTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>06 §1.1, copied verbatim: (type, member, code, status, title).</summary>
    public static TheoryData<string, string, string, int, string> ErrorTable => new()
    {
        { "cart", nameof(CartErrors.ItemUnavailable), "cart.item_unavailable", 409, "هذا المنتج غير متاح حالياً" },
        { "cart", nameof(CartErrors.ItemOutOfStock), "cart.item_out_of_stock", 409, "الكمية المطلوبة غير متوفرة حالياً" },
        { "cart", nameof(CartErrors.MaxPerOrderExceeded), "cart.max_per_order_exceeded", 409, "تجاوزت الحد الأقصى المسموح به من هذا المنتج في الطلب الواحد" },
        { "cart", nameof(CartErrors.LineLimitReached), "cart.line_limit_reached", 409, "وصلت للحد الأقصى لعدد المنتجات في السلة" },
        { "cart", nameof(CartErrors.NotFound), "common.not_found", 404, "العنصر المطلوب غير موجود" },
        { "pricing", nameof(PricingErrors.CodeTaken), "pricing.code_taken", 409, "كود الخصم مستخدم بالفعل" },
        { "pricing", nameof(PricingErrors.StatusTransitionInvalid), "pricing.status_transition_invalid", 409, "لا يمكن تغيير الحالة بهذا الشكل" },
        { "pricing", nameof(PricingErrors.NotEditable), "pricing.not_editable", 409, "لا يمكن تعديل عنصر منتهي" },
        { "pricing", nameof(PricingErrors.NotFound), "common.not_found", 404, "العنصر المطلوب غير موجود" },
        { "pricing", nameof(PricingErrors.PreconditionFailed), "common.precondition_failed", 412, "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى" },
    };

    [Theory]
    [MemberData(nameof(ErrorTable))]
    public async Task Error_RendersTheDocumentedProblem(string type, string member, string code, int status, string title)
    {
        var response = await factory.CreateClient().GetAsync($"/api/v1/test/{type}-errors/{member}", Ct);

        var body = await response.ShouldBeProblemAsync((HttpStatusCode)status, code);
        body.GetProperty("title").GetString().ShouldBe(title);
    }

    [Fact]
    public void EveryErrorMember_IsCoveredByTheDocumentedTable()
    {
        var documented = ErrorTable.Select(row => row.Data.Item2).ToList();
        var members = new[] { typeof(CartErrors), typeof(PricingErrors) }
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(Error)).Select(f => f.Name));

        members.ShouldBe(documented, ignoreOrder: true);
        CartErrors.All.Concat(PricingErrors.All).Select(e => e.Code)
            .ShouldBe(ErrorTable.Select(row => row.Data.Item3).Where(c => !c.StartsWith("common.", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task CartQuotePolicy_LimitsEachCustomerSeparately()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:Policies:cart-quote:PermitLimit", "3"));
        var first = await factory.SignInCompleteCustomerAsync();
        var second = await factory.SignInCompleteCustomerAsync();
        var firstClient = limited.CreateClient();
        firstClient.DefaultRequestHeaders.Authorization = new("Bearer", first.AccessToken);
        var secondClient = limited.CreateClient();
        secondClient.DefaultRequestHeaders.Authorization = new("Bearer", second.AccessToken);

        for (var i = 0; i < 3; i++)
        {
            (await firstClient.GetAsync("/api/v1/cart", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var rejected = await firstClient.DeleteAsync("/api/v1/cart", Ct);
        await rejected.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
        rejected.Headers.RetryAfter.ShouldNotBeNull();
        (await secondClient.GetAsync("/api/v1/cart", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
