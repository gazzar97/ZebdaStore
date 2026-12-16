using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Hosting;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Common;
using Zebda.Domain.Ordering;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 19 (checkout/order Problem Details of 06 §1.1) and the per-customer <c>checkout</c> limit (AC 5).</summary>
[Collection(ApiCollection.Name)]
public class OrderingProblemDetailsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>06 §1.1, copied verbatim: (type, member, code, status, title, carries quote).</summary>
    public static TheoryData<string, string, string, int, string, bool> ErrorTable => new()
    {
        { "checkout", nameof(CheckoutErrors.CartEmpty), "checkout.cart_empty", 409, "سلتك فاضية، أضف منتجات الأول", false },
        { "checkout", nameof(CheckoutErrors.CartHasIssues), "checkout.cart_has_issues", 409, "بعض المنتجات في السلة غير متاحة، راجع السلة", true },
        { "checkout", nameof(CheckoutErrors.PromoInvalid), "pricing.promo_invalid", 422, "كود الخصم غير صالح", true },
        { "checkout", nameof(CheckoutErrors.PromoLimitReached), "pricing.promo_limit_reached", 422, "تم استخدام كود الخصم للحد الأقصى", true },
        { "checkout", nameof(CheckoutErrors.PromoNotApplicable), "pricing.promo_not_applicable", 422, "كود الخصم لا ينطبق على هذا الطلب", true },
        { "checkout", nameof(CheckoutErrors.PromoNotCombinable), "pricing.promo_not_combinable", 422, "لا يمكن استخدام كود الخصم مع العروض الحالية", true },
        { "checkout", nameof(CheckoutErrors.BelowMinimumOrder), "checkout.below_minimum_order", 409, "إجمالي الطلب أقل من الحد الأدنى", true },
        { "checkout", nameof(CheckoutErrors.PriceChanged), "checkout.price_changed", 409, "تغيّر إجمالي الطلب، راجع الإجمالي الجديد", true },
        { "checkout", nameof(CheckoutErrors.InsufficientStock), "checkout.insufficient_stock", 409, "بعض المنتجات نفدت أثناء تأكيد الطلب، راجع السلة", true },
        { "checkout", nameof(CheckoutErrors.CustomerBlocked), "customer.blocked", 403, "تم إيقاف حسابك، تواصل مع خدمة العملاء", false },
        { "checkout", nameof(CheckoutErrors.Unauthorized), "common.unauthorized", 401, "يجب تسجيل الدخول أولاً", false },
        { "checkout", nameof(CheckoutErrors.IdempotencyInProgress), "common.idempotency_in_progress", 409, "الطلب نفسه ما زال قيد التنفيذ، حاول بعد قليل", false },
        { "order", nameof(OrderErrors.CannotCancel), "order.cannot_cancel", 409, "لا يمكن إلغاء الطلب في حالته الحالية", false },
        { "order", nameof(OrderErrors.InvalidTransition), "order.invalid_transition", 409, "لا يمكن تغيير حالة الطلب بهذا الشكل", false },
        { "order", nameof(OrderErrors.NotFound), "common.not_found", 404, "العنصر المطلوب غير موجود", false },
    };

    [Theory]
    [MemberData(nameof(ErrorTable))]
    public async Task Error_RendersTheDocumentedProblem(string type, string member, string code, int status, string title, bool carriesQuote)
    {
        var response = await factory.CreateClient().GetAsync($"/api/v1/test/{type}-errors/{member}", Ct);

        var body = await response.ShouldBeProblemAsync((HttpStatusCode)status, code);
        body.GetProperty("title").GetString().ShouldBe(title);
        var error = (Error)(type == "order" ? typeof(OrderErrors) : typeof(CheckoutErrors)).GetField(member)!.GetValue(null)!;
        CheckoutErrors.CarriesQuote(error).ShouldBe(carriesQuote);
    }

    [Fact]
    public void EveryErrorMember_IsCoveredByTheDocumentedTable()
    {
        var documented = ErrorTable.Select(row => row.Data.Item2).ToList();
        var members = new[] { typeof(CheckoutErrors), typeof(OrderErrors) }
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(Error)).Select(f => f.Name));

        members.ShouldBe(documented, ignoreOrder: true);
    }

    [Fact]
    public async Task ExtensionMembers_AreRenderedTopLevel_AndReservedMembersWin()
    {
        var buyer = await factory.NewBuyerAsync();
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        await buyer.Client.SetItemOkAsync(variantId, 2);

        var body = await (await buyer.PlaceOrderAsync(1)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.price_changed");

        var quote = body.GetProperty("quote");
        quote.GetProperty("lines")[0].GetProperty("variantId").GetGuid().ShouldBe(variantId);
        quote.GetProperty("lines")[0].GetProperty("availability").GetString().ShouldBe("Available");
        body.GetProperty("code").GetString().ShouldBe("checkout.price_changed");
    }

    [Fact]
    public async Task CheckoutPolicy_LimitsEachCustomerSeparately()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:Policies:checkout:PermitLimit", "2"));
        var first = await factory.NewBuyerAsync();
        var second = await factory.NewBuyerAsync();
        var firstClient = limited.CreateClient();
        firstClient.DefaultRequestHeaders.Authorization = new("Bearer", first.Session.AccessToken);
        var secondClient = limited.CreateClient();
        secondClient.DefaultRequestHeaders.Authorization = new("Bearer", second.Session.AccessToken);

        for (var i = 0; i < 2; i++)
        {
            (await firstClient.PlaceOrderAsync(first.AddressId, 0)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }

        var rejected = await firstClient.PlaceOrderAsync(first.AddressId, 0);
        await rejected.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
        rejected.Headers.RetryAfter.ShouldNotBeNull();
        (await firstClient.GetAsync("/api/v1/orders", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await secondClient.PlaceOrderAsync(second.AddressId, 0)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}
