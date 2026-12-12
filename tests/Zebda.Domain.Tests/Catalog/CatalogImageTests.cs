using Zebda.Domain.Catalog;
using Zebda.Domain.Common;
using static Zebda.Domain.Tests.Catalog.CatalogTestData;

namespace Zebda.Domain.Tests.Catalog;

public class CatalogImageTests
{
    [Theory]
    [InlineData(100, 100, true)]
    [InlineData(8000, 6250, true)]
    [InlineData(99, 500, false)]
    [InlineData(9000, 100, false)]
    [InlineData(8000, 8000, false)]
    public void AreValidDimensions(int width, int height, bool valid) => CatalogImage.AreValidDimensions(width, height).ShouldBe(valid);

    [Fact]
    public void Create_KeepsMetadata_AndRejectsUnknownTypes()
    {
        var admin = Guid.NewGuid();
        var image = CatalogImage.Create("image/png", 1234, [1, 2, 3], 1500, 2000, admin, Now);

        image.SourceContentType.ShouldBe("image/png");
        image.SourceByteLength.ShouldBe(1234);
        image.OriginalWidth.ShouldBe(1500);
        image.OriginalHeight.ShouldBe(2000);
        image.CreatedByAdminId.ShouldBe(admin);
        image.ShouldBeAssignableTo<IAuditable>();
        Should.Throw<ArgumentException>(() => CatalogImage.Create("image/gif", 1, [1], 100, 100, null, Now));
    }

    [Fact]
    public void Rendition_IsNotAuditable()
    {
        var rendition = CatalogImageRendition.Create(Guid.NewGuid(), ImageSize.Medium, 600, 450, [1, 2], Now);

        rendition.ByteLength.ShouldBe(2);
        rendition.Size.ShouldBe(ImageSize.Medium);
        rendition.ShouldNotBeAssignableTo<IAuditable>();
    }

    [Theory]
    [InlineData(ImageSize.Thumb, "thumb", 200)]
    [InlineData(ImageSize.Medium, "medium", 600)]
    [InlineData(ImageSize.Large, "large", 1200)]
    public void ImageSizes_KeysAndEdges(ImageSize size, string key, int edge)
    {
        size.ToKey().ShouldBe(key);
        size.MaxEdge().ShouldBe(edge);
        ImageSizes.TryParse(key, out var parsed).ShouldBeTrue();
        parsed.ShouldBe(size);
    }

    [Fact]
    public void ImageSizes_UnknownValues()
    {
        ImageSizes.TryParse("huge", out _).ShouldBeFalse();
        ImageSizes.TryParse("THUMB", out _).ShouldBeFalse();
        ImageSizes.TryParse(null, out _).ShouldBeFalse();
        Should.Throw<ArgumentOutOfRangeException>(() => ((ImageSize)9).ToKey());
        Should.Throw<ArgumentOutOfRangeException>(() => ((ImageSize)9).MaxEdge());
    }

    [Fact]
    public void Fit_KeepsAspect_AndNeverUpscales()
    {
        ImageSize.Large.Fit(1500, 2000).ShouldBe((900, 1200));
        ImageSize.Thumb.Fit(1500, 2000).ShouldBe((150, 200));
        ImageSize.Large.Fit(150, 100).ShouldBe((150, 100));
        ImageSize.Thumb.Fit(8000, 100).ShouldBe((200, 2));
        ImageSize.Thumb.Fit(8000, 10).ShouldBe((200, 1));
        Should.Throw<ArgumentOutOfRangeException>(() => ImageSize.Thumb.Fit(0, 10));
    }
}
