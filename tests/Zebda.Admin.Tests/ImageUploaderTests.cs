using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC 25: product images — client-side size check, API titles, reorder and remove.</summary>
public sealed class ImageUploaderTests : ComponentTestBase
{
    private readonly List<IReadOnlyList<ImageUrls>> _changes = [];

    private IRenderedComponent<ImageUploader> RenderUploader(params ImageUrls[] images) =>
        Render<ImageUploader>(p => p
            .Add(u => u.Images, images)
            .Add(u => u.ImagesChanged, list => _changes.Add(list)));

    [Fact]
    public void FileAboveFiveMegabytes_IsRejectedInTheBrowser()
    {
        var uploader = RenderUploader();

        uploader.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(new byte[ImageUploader.MaxFileBytes + 1], "big.jpg", contentType: "image/jpeg"));

        uploader.WaitForAssertion(() => uploader.Find(".upload-error").TextContent.ShouldBe(ImageUploader.TooLargeMessage));
        Api.DidNotReceive().AdminUploadImageAsync(Arg.Any<FileParameter>(), Arg.Any<CancellationToken>());
        _changes.ShouldBeEmpty();
    }

    [Fact]
    public void InvalidImage_ShowsTheApiTitle()
    {
        Api.AdminUploadImageAsync(Arg.Any<FileParameter>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(400, "image.invalid", "الصورة غير صالحة، استخدم صورة JPEG أو PNG أو WebP"));
        var uploader = RenderUploader();

        uploader.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "fake.jpg", contentType: "image/jpeg"));

        uploader.WaitForAssertion(() => uploader.Find(".upload-error").TextContent.ShouldBe("الصورة غير صالحة، استخدم صورة JPEG أو PNG أو WebP"));
        _changes.ShouldBeEmpty();
    }

    [Fact]
    public void Upload_AppendsTheNewImage()
    {
        var existing = CatalogFakes.Image();
        var id = Guid.NewGuid();
        Api.AdminUploadImageAsync(Arg.Any<FileParameter>(), Arg.Any<CancellationToken>()).Returns(new UploadImageResponse
        {
            ImageId = id,
            Width = 800,
            Height = 600,
            ThumbUrl = $"/api/v1/images/{id}/thumb",
            MediumUrl = $"/api/v1/images/{id}/medium",
            LargeUrl = $"/api/v1/images/{id}/large",
        });
        var uploader = RenderUploader(existing);

        uploader.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "photo.jpg", contentType: "image/jpeg"));

        uploader.WaitForAssertion(() => _changes.Count.ShouldBe(1));
        _changes[0].Select(i => i.Id).ShouldBe([existing.Id, id]);
        Api.Received(1).AdminUploadImageAsync(Arg.Is<FileParameter>(f => f.FileName == "photo.jpg" && f.ContentType == "image/jpeg"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Tiles_ShowTheMainImage_AndReorderOrRemove()
    {
        var a = CatalogFakes.Image();
        var b = CatalogFakes.Image();
        var c = CatalogFakes.Image();
        var uploader = RenderUploader(a, b, c);

        uploader.FindAll("img.image-preview")[0].GetAttribute("src").ShouldBe(PublicApi + a.ThumbUrl);
        uploader.FindAll(".main-image").Count.ShouldBe(1);
        uploader.FindAll(".move-earlier")[0].HasAttribute("disabled").ShouldBeTrue();
        uploader.FindAll(".move-later")[2].HasAttribute("disabled").ShouldBeTrue();

        await uploader.FindAll(".move-earlier")[1].ClickAsync();
        await uploader.FindAll(".move-later")[1].ClickAsync();
        await uploader.FindAll(".remove-image")[0].ClickAsync();

        _changes.Select(list => list.Select(i => i.Id).ToArray()).ShouldBe(
            [
                [b.Id, a.Id, c.Id],
                [a.Id, c.Id, b.Id],
                [b.Id, c.Id],
            ]);
    }

    [Fact]
    public void ReadOnly_HidesTheControls()
    {
        var uploader = Render<ImageUploader>(p => p.Add(u => u.Images, [CatalogFakes.Image()]).Add(u => u.ReadOnly, true));

        uploader.FindAll(".move-earlier").ShouldBeEmpty();
        uploader.FindAll(".remove-image").ShouldBeEmpty();
        uploader.FindAll(".upload-button").ShouldBeEmpty();
    }
}
