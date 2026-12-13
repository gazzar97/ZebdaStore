using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 12 over HTTP: validation, renditions, dedupe and body limits of <c>POST /admin/images</c>.</summary>
[Collection(ApiCollection.Name)]
public class ImageUploadTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<long> CountAsync(string table, Guid imageId) =>
        factory.QueryAsync($"select count(*) from catalog.{table} where {(table == "images" ? "id" : "image_id")} = '{imageId}'", r => r.GetInt64(0))
            .ContinueWith(t => t.Result[0], TaskScheduler.Default);

    [Fact]
    public async Task JpegWithOrientation6_IsStoredUpright_WithThreeWebpRenditions()
    {
        var admin = await factory.SuperAdminClientAsync();

        var response = await admin.UploadImageAsync(TestImages.JpegWithOrientation(2000, 1500, 6));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        var id = body.GetProperty("imageId").GetGuid();
        body.GetProperty("width").GetInt32().ShouldBe(1500);
        body.GetProperty("height").GetInt32().ShouldBe(2000);
        body.GetProperty("thumbUrl").GetString().ShouldBe($"/api/v1/images/{id}/thumb");
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/images/{id}/large");

        var edges = new List<int>();
        foreach (var size in new[] { "thumb", "medium", "large" })
        {
            var image = await factory.Client().GetAsync($"/api/v1/images/{id}/{size}", Ct);
            image.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");
            var bytes = await image.Content.ReadAsByteArrayAsync(Ct);
            var info = TestImages.Inspect(bytes);
            info.Format.ShouldBe(SKEncodedImageFormat.Webp);
            info.Origin.ShouldBe(SKEncodedOrigin.TopLeft);
            Encoding.ASCII.GetString(bytes).ShouldNotContain("Exif");
            edges.Add(Math.Max(info.Width, info.Height));
        }

        edges.ShouldBe([200, 600, 1200]);
        (await CountAsync("image_renditions", id)).ShouldBe(3);
    }

    [Fact]
    public async Task SmallPng_IsNeverUpscaled_AndWebpIsAccepted()
    {
        var admin = await factory.SuperAdminClientAsync();

        var png = await admin.UploadImageAsync(TestImages.Png(150, 100, alpha: true, color: SKColors.Teal), "a.png", "image/png");
        png.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await png.JsonAsync()).GetProperty("imageId").GetGuid();
        foreach (var size in new[] { "thumb", "medium", "large" })
        {
            var info = TestImages.Inspect(await factory.Client().GetByteArrayAsync($"/api/v1/images/{id}/{size}", Ct));
            info.Width.ShouldBeLessThanOrEqualTo(150);
            info.Height.ShouldBeLessThanOrEqualTo(100);
        }

        (await admin.UploadImageAsync(TestImages.Webp(500, 400, SKColors.Orchid), "a.webp", "image/webp")).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task SameBytes_AreDeduplicated_EvenInParallel()
    {
        var admin = await factory.SuperAdminClientAsync();
        var bytes = TestImages.UniqueJpeg();

        var first = await admin.UploadImageAsync(bytes);
        var again = await admin.UploadImageAsync(bytes);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
        var id = (await first.JsonAsync()).GetProperty("imageId").GetGuid();
        (await again.JsonAsync()).GetProperty("imageId").GetGuid().ShouldBe(id);
        (await CountAsync("image_renditions", id)).ShouldBe(3);

        var parallelBytes = TestImages.UniqueJpeg();
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => admin.UploadImageAsync(parallelBytes)));
        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(3);
        var ids = new HashSet<Guid>();
        foreach (var r in responses)
        {
            ids.Add((await r.JsonAsync()).GetProperty("imageId").GetGuid());
        }

        ids.Count.ShouldBe(1);
        (await CountAsync("images", ids.Single())).ShouldBe(1);
    }

    [Fact]
    public async Task InvalidFiles_AreRejected()
    {
        var admin = await factory.SuperAdminClientAsync();

        await (await admin.UploadImageAsync(TestImages.Gif, "a.gif", "image/gif")).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "image.invalid");
        await (await admin.UploadImageAsync(Encoding.UTF8.GetBytes("not an image at all"), "fake.jpg")).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "image.invalid");
        await (await admin.UploadImageAsync([], "empty.jpg")).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "image.invalid");
        await (await admin.PostAsync("/api/v1/admin/images", new MultipartFormDataContent { { new StringContent("x"), "other" } }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "image.invalid");
        await (await admin.UploadImageAsync(TestImages.Jpeg(90, 500))).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "image.dimensions_invalid");
        await (await admin.UploadImageAsync(TestImages.Jpeg(9000, 100))).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "image.dimensions_invalid");
        await (await admin.UploadImageAsync(TestImages.JpegDeclaring(10000, 10000))).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "image.dimensions_invalid");
    }

    [Fact]
    public async Task FileAboveFiveMegabytes_IsTooLarge()
    {
        var admin = await factory.SuperAdminClientAsync();

        var response = await admin.UploadImageAsync(new byte[(5 * 1024 * 1024) + 1]);

        await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "image.too_large");
    }

    [Fact]
    public async Task BodyAboveSixMegabytes_IsRejectedByTheFramework()
    {
        var admin = await factory.SuperAdminClientAsync();

        var response = await admin.UploadImageAsync(new byte[7 * 1024 * 1024]);

        await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "common.request_rejected");
    }

    [Fact]
    public async Task Upload_RequiresCatalogWrite()
    {
        var catalog = await factory.AdminClientAsync("CatalogManager");
        var orders = await factory.AdminClientAsync("OrdersManager");
        var marketing = await factory.AdminClientAsync("MarketingManager");

        await (await marketing.UploadImageAsync(TestImages.UniqueJpeg())).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "common.forbidden");
        (await catalog.UploadImageAsync(TestImages.UniqueJpeg())).StatusCode.ShouldBe(HttpStatusCode.Created);
        await (await orders.UploadImageAsync(TestImages.UniqueJpeg())).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "common.forbidden");
        (await factory.Client().UploadImageAsync(TestImages.UniqueJpeg())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Discard_LeavesNoPendingInsertsForTheLosingImage()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Zebda.Infrastructure.Persistence.ZebdaDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<Zebda.Application.Catalog.Images.IImageStore>();
        var now = DateTimeOffset.UtcNow;
        var image = Zebda.Domain.Catalog.CatalogImage.Create("image/jpeg", 10, System.Security.Cryptography.RandomNumberGenerator.GetBytes(32), 400, 300, null, now);
        var renditions = new[] { Zebda.Domain.Catalog.CatalogImageRendition.Create(image.Id, Zebda.Domain.Catalog.ImageSize.Thumb, 200, 150, [1], now) };
        store.Add(image, renditions);
        db.Add(new Zebda.Infrastructure.Platform.AuditLog { Id = Guid.CreateVersion7(), Action = "catalog_image.create", EntityType = "catalog_image", EntityId = image.Id.ToString(), CreatedAt = now });
        db.Add(new Zebda.Infrastructure.Platform.AuditLog { Id = Guid.CreateVersion7(), Action = "category.create", EntityType = "category", EntityId = Guid.NewGuid().ToString(), CreatedAt = now });

        store.Discard(image, renditions);

        var pending = db.ChangeTracker.Entries().Where(e => e.State != Microsoft.EntityFrameworkCore.EntityState.Detached).Select(e => e.Entity).ToList();
        pending.ShouldHaveSingleItem().ShouldBeOfType<Zebda.Infrastructure.Platform.AuditLog>().EntityType.ShouldBe("category");
    }
}
