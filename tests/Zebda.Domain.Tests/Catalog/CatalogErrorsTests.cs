using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Domain.Tests.Catalog;

public class CatalogErrorsTests
{
    [Fact]
    public void Table_MatchesDocs06()
    {
        CatalogErrors.All.Select(e => (e.Code, e.Type)).ShouldBe(
        [
            ("catalog.category_invalid_parent", ErrorType.Conflict),
            ("catalog.category_name_taken", ErrorType.Conflict),
            ("catalog.slug_taken", ErrorType.Conflict),
            ("catalog.sku_taken", ErrorType.Conflict),
            ("catalog.product_not_activatable", ErrorType.Conflict),
            ("catalog.stock_negative", ErrorType.Conflict),
            ("image.invalid", ErrorType.Validation),
            ("image.too_large", ErrorType.PayloadTooLarge),
            ("image.dimensions_invalid", ErrorType.Validation),
        ]);
        CatalogErrors.All.ShouldAllBe(e => !string.IsNullOrWhiteSpace(e.Title));
    }

    [Fact]
    public void Field_IsAValidationErrorForOneField()
    {
        var error = CatalogErrors.Field("sku", "رسالة");

        error.Code.ShouldBe("common.validation_failed");
        error.Type.ShouldBe(ErrorType.Validation);
        error.FieldErrors!["sku"].ShouldBe(["رسالة"]);
        CatalogErrors.NotFound.Type.ShouldBe(ErrorType.NotFound);
        CatalogErrors.PreconditionFailed.Type.ShouldBe(ErrorType.PreconditionFailed);
    }
}
