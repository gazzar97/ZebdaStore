using Microsoft.Extensions.Options;
using SkiaSharp;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Catalog;
using Zebda.Infrastructure.Catalog.Images;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 12 at the processor level: format from the bytes, header dimension checks, EXIF orientation, no upscaling.</summary>
public class SkiaImageProcessorTests
{
    private static async Task<Zebda.Domain.Common.Result<Zebda.Application.Catalog.Images.ProcessedImage>> ProcessAsync(byte[] bytes)
    {
        using var processor = new SkiaImageProcessor(Options.Create(new CatalogImagesOptions()));
        return await processor.ProcessAsync(bytes, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task JpegWithExifOrientation6_IsRotated_AndStripped()
    {
        var result = await ProcessAsync(TestImages.JpegWithOrientation(2000, 1500, 6));

        result.IsSuccess.ShouldBeTrue();
        var image = result.Value;
        image.SourceContentType.ShouldBe("image/jpeg");
        (image.Width, image.Height).ShouldBe((1500, 2000));
        image.Renditions.Select(r => Math.Max(r.Width, r.Height)).ShouldBe([200, 600, 1200]);
        foreach (var rendition in image.Renditions)
        {
            var decoded = TestImages.Inspect(rendition.Webp);
            decoded.Format.ShouldBe(SKEncodedImageFormat.Webp);
            (decoded.Width, decoded.Height).ShouldBe((rendition.Width, rendition.Height));
            decoded.Height.ShouldBeGreaterThan(decoded.Width);
            decoded.Origin.ShouldBe(SKEncodedOrigin.TopLeft);
        }

        // The red marker (top-left in the stored pixels) ends up top-right after a 90° clockwise rotation.
        using var large = SKBitmap.Decode(image.Renditions[2].Webp);
        large.GetPixel(large.Width - 20, 20).Red.ShouldBeGreaterThan((byte)200);
        large.GetPixel(20, 20).Red.ShouldBeLessThan((byte)230);
    }

    [Fact]
    public async Task SmallPngWithAlpha_IsNeverUpscaled()
    {
        var result = await ProcessAsync(TestImages.Png(150, 100, alpha: true));

        result.IsSuccess.ShouldBeTrue();
        result.Value.SourceContentType.ShouldBe("image/png");
        result.Value.Renditions.ShouldAllBe(r => r.Width <= 150 && r.Height <= 100);
        result.Value.Renditions[2].Width.ShouldBe(150);
    }

    [Fact]
    public async Task Webp_IsAccepted()
    {
        var result = await ProcessAsync(TestImages.Webp(640, 480));

        result.IsSuccess.ShouldBeTrue();
        result.Value.SourceContentType.ShouldBe("image/webp");
        result.Value.Renditions[1].Width.ShouldBe(600);
    }

    [Fact]
    public async Task LargeJpeg_IsDecodedScaledDown()
    {
        var result = await ProcessAsync(TestImages.Jpeg(4000, 3000));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Renditions[2].Width.ShouldBe(1200);
        result.Value.Renditions[2].Height.ShouldBe(900);
    }

    [Fact]
    public async Task GifTextAndEmpty_AreInvalid()
    {
        (await ProcessAsync(TestImages.Gif)).Error.ShouldBe(CatalogErrors.ImageInvalid);
        (await ProcessAsync("not an image"u8.ToArray())).Error.ShouldBe(CatalogErrors.ImageInvalid);
        (await ProcessAsync([])).Error.ShouldBe(CatalogErrors.ImageInvalid);
    }

    [Theory]
    [InlineData(90, 500)]
    [InlineData(9000, 100)]
    public async Task OutOfRangeDimensions_AreRejected(int width, int height) =>
        (await ProcessAsync(TestImages.Png(width, height))).Error.ShouldBe(CatalogErrors.ImageDimensionsInvalid);

    [Fact]
    public async Task OversizeHeader_IsRejectedBeforeDecoding() =>
        (await ProcessAsync(TestImages.JpegDeclaring(10000, 10000))).Error.ShouldBe(CatalogErrors.ImageDimensionsInvalid);

    [Theory]
    [InlineData(SKEncodedOrigin.TopRight)]
    [InlineData(SKEncodedOrigin.BottomRight)]
    [InlineData(SKEncodedOrigin.BottomLeft)]
    [InlineData(SKEncodedOrigin.LeftTop)]
    [InlineData(SKEncodedOrigin.RightTop)]
    [InlineData(SKEncodedOrigin.RightBottom)]
    [InlineData(SKEncodedOrigin.LeftBottom)]
    [InlineData(SKEncodedOrigin.TopLeft)]
    public void Orient_SwapsAxesForQuarterTurns(SKEncodedOrigin origin)
    {
        using var source = new SKBitmap(new SKImageInfo(40, 20, SKColorType.Rgba8888, SKAlphaType.Premul));
        var oriented = SkiaImageProcessor.Orient(source, origin);
        using var owned = ReferenceEquals(oriented, source) ? null : oriented;

        var swaps = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        (oriented.Width, oriented.Height).ShouldBe(swaps ? (20, 40) : (40, 20));
    }

    [Theory]
    [InlineData(SKEncodedOrigin.TopLeft)]
    [InlineData((SKEncodedOrigin)0)]
    public void Orient_WithoutATransform_ReturnsTheSameInstance(SKEncodedOrigin origin)
    {
        using var source = new SKBitmap(new SKImageInfo(40, 20, SKColorType.Rgba8888, SKAlphaType.Premul));

        SkiaImageProcessor.Orient(source, origin).ShouldBeSameAs(source);
    }

    [Fact]
    public void Reduce_ReturnsTheSameInstanceAtTheTargetSize_AndScalesOtherwise()
    {
        using var source = new SKBitmap(new SKImageInfo(4800, 3600, SKColorType.Rgba8888, SKAlphaType.Premul));

        SkiaImageProcessor.Reduce(source, 4800, 3600).ShouldBeSameAs(source);
        using var reduced = SkiaImageProcessor.Reduce(source, 1200, 900);
        reduced.ShouldNotBeSameAs(source);
        (reduced.Width, reduced.Height).ShouldBe((1200, 900));
        source.IsNull.ShouldBeFalse();
    }

    [Fact]
    public async Task LargePng_IsReducedOnce_AndRenditionsCarryNoIccProfile()
    {
        var result = await ProcessAsync(TestImages.Png(6000, 4000));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Renditions.Select(r => (r.Width, r.Height)).ShouldBe([(200, 133), (600, 400), (1200, 800)]);
        result.Value.Renditions.ShouldAllBe(r => !System.Text.Encoding.ASCII.GetString(r.Webp).Contains("ICCP") && !System.Text.Encoding.ASCII.GetString(r.Webp).Contains("EXIF"));
    }
}
