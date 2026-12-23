using System.Net;
using System.Reflection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 20: every catalog error renders as the Problem Details of docs/06 §1.1.</summary>
[Collection(ApiCollection.Name)]
public class CatalogProblemDetailsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>docs/06 §1.1 «Catalog error codes», copied verbatim: (member, code, status, title).</summary>
    public static TheoryData<string, string, int, string> CatalogTable => new()
    {
        { nameof(CatalogErrors.CategoryInvalidParent), "catalog.category_invalid_parent", 409, "لا يمكن وضع القسم تحت هذا القسم" },
        { nameof(CatalogErrors.CategoryNameTaken), "catalog.category_name_taken", 409, "يوجد قسم بنفس الاسم في هذا المستوى" },
        { nameof(CatalogErrors.SlugTaken), "catalog.slug_taken", 409, "الرابط المختصر مستخدم بالفعل" },
        { nameof(CatalogErrors.SkuTaken), "catalog.sku_taken", 409, "رمز SKU مستخدم بالفعل" },
        { nameof(CatalogErrors.ProductNotActivatable), "catalog.product_not_activatable", 409, "لا يمكن تفعيل المنتج قبل إضافة عبوة مفعّلة" },
        { nameof(CatalogErrors.StockNegative), "catalog.stock_negative", 409, "الكمية في المخزون لا تكفي لهذا التعديل" },
        { nameof(CatalogErrors.ImageInvalid), "image.invalid", 400, "الصورة غير صالحة، استخدم صورة JPEG أو PNG أو WebP" },
        { nameof(CatalogErrors.ImageTooLarge), "image.too_large", 413, "حجم الصورة أكبر من 5 ميجابايت" },
        { nameof(CatalogErrors.ImageDimensionsInvalid), "image.dimensions_invalid", 400, "أبعاد الصورة غير مناسبة، يجب أن يكون كل بُعد بين 100 و8000 بكسل" },
        { nameof(CatalogErrors.NotFound), "common.not_found", 404, "العنصر المطلوب غير موجود" },
        { nameof(CatalogErrors.PreconditionFailed), "common.precondition_failed", 412, "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى" },
        { nameof(CatalogErrors.IdempotencyKeyReused), "common.idempotency_key_reused", 422, "تم استخدام مفتاح منع التكرار نفسه مع طلب مختلف" },
    };

    [Theory]
    [MemberData(nameof(CatalogTable))]
    public async Task CatalogError_RendersTheDocumentedProblem(string member, string code, int status, string title)
    {
        var response = await factory.CreateClient().GetAsync($"/api/v1/test/catalog-errors/{member}", Ct);

        var body = await response.ShouldBeProblemAsync((HttpStatusCode)status, code);
        body.GetProperty("title").GetString().ShouldBe(title);
    }

    [Fact]
    public void EveryCatalogErrorMember_IsCoveredByTheDocumentedTable()
    {
        var documented = CatalogTable.Select(row => row.Data.Item1).ToList();

        typeof(CatalogErrors).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(Error))
            .Select(f => f.Name).ShouldBe(documented, ignoreOrder: true);
        CatalogErrors.All.Select(e => e.Code).ShouldBe(CatalogTable.Select(row => row.Data.Item2).Where(code => !code.StartsWith("common.", StringComparison.Ordinal)));
    }
}
