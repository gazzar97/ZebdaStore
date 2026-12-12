using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC 25: price inputs → piastres, Cairo sale dates → UTC.</summary>
public sealed class PriceFormTests
{
    [Fact]
    public void ValidInputs_AreConverted()
    {
        var form = new PriceForm { Price = "45.5", SalePrice = "39", SaleStartsAt = "2026-12-20T10:00", SaleEndsAt = "2026-12-21T00:00:30" };

        form.TryBuild(out var values, out var errors).ShouldBeTrue();

        errors.Any.ShouldBeFalse();
        values.Price.ShouldBe(4550);
        values.SalePrice.ShouldBe(3900);
        values.SaleStartsAt.ShouldBe(new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero));
        values.SaleEndsAt.ShouldBe(new DateTimeOffset(2026, 12, 20, 22, 0, 30, TimeSpan.Zero));
    }

    [Fact]
    public void InvalidInputs_GiveFieldErrors()
    {
        var form = new PriceForm { Price = "45.555", SalePrice = "0", SaleStartsAt = "tomorrow", SaleEndsAt = "2026-13-01T00:00" };

        form.TryBuild(out _, out var errors).ShouldBeFalse();

        errors.Has("price").ShouldBeTrue();
        errors.Has("salePrice").ShouldBeTrue();
        errors.Has("saleStartsAt").ShouldBeTrue();
        errors.Has("saleEndsAt").ShouldBeTrue();
        errors.Of("price").ShouldBe(PriceForm.AmountError);
    }

    [Fact]
    public void From_ShowsCairoTimes_AndEgpAmounts()
    {
        var form = PriceForm.From(new AdminVariantResponse
        {
            Price = 4550,
            SalePrice = 3900,
            SaleStartsAt = new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero),
            Name = "x",
            Sku = "X",
        });

        form.Price.ShouldBe("45.50");
        form.SalePrice.ShouldBe("39.00");
        form.SaleStartsAt.ShouldBe("2026-12-20T10:00");
        form.SaleEndsAt.ShouldBeNull();
        PriceForm.TryParseCairoInput(null, out var none).ShouldBeTrue();
        none.ShouldBeNull();
    }
}
