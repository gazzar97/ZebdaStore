using System.Security.Cryptography;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Application.Catalog.Images;

/// <summary><c>POST /admin/images</c> response (docs/06 §3.2).</summary>
public sealed record UploadImageResponse(Guid ImageId, int Width, int Height, string ThumbUrl, string MediumUrl, string LargeUrl)
{
    public static UploadImageResponse For(Guid id, int width, int height) =>
        new(id, width, height, CatalogImageUrls.For(id, ImageSize.Thumb), CatalogImageUrls.For(id, ImageSize.Medium), CatalogImageUrls.For(id, ImageSize.Large));
}

/// <summary>The upload outcome; <see cref="Created"/> is <c>false</c> when identical bytes were uploaded before (200).</summary>
public sealed record UploadImageResult(UploadImageResponse Image, bool Created);

/// <summary>The uploaded file part (≤ 6 MB request); empty → <c>image.invalid</c>.</summary>
public sealed record UploadImageCommand(byte[] Content);

/// <summary><c>GET /images/{id}/{size}</c>.</summary>
public sealed record GetImageRenditionQuery(Guid ImageId, ImageSize Size);

/// <summary>
/// Size check → SHA-256 dedupe → process → save. A concurrent identical upload that wins the unique <c>sha256</c>
/// race is returned as the existing image (D-037).
/// </summary>
internal sealed class UploadImageHandler(
    IImageProcessor processor,
    IImageStore store,
    IUnitOfWork unitOfWork,
    ICurrentActor actor,
    TimeProvider timeProvider) : ICommandHandler<UploadImageCommand, Result<UploadImageResult>>
{
    public async Task<Result<UploadImageResult>> HandleAsync(UploadImageCommand command, CancellationToken cancellationToken)
    {
        var content = command.Content;
        if (content is null || content.Length == 0)
        {
            return CatalogErrors.ImageInvalid;
        }

        if (content.Length > CatalogImage.MaxByteLength)
        {
            return CatalogErrors.ImageTooLarge;
        }

        var sha256 = SHA256.HashData(content);
        if (await store.FindBySha256Async(sha256, cancellationToken) is { } existing)
        {
            return Existing(existing);
        }

        var processed = await processor.ProcessAsync(content, cancellationToken);
        if (processed.IsFailure)
        {
            return processed.Error;
        }

        var now = timeProvider.GetUtcNow();
        var source = processed.Value;
        var adminId = actor.Kind == ActorKind.Admin ? actor.Id : null;
        var image = CatalogImage.Create(source.SourceContentType, content.Length, sha256, source.Width, source.Height, adminId, now);
        var renditions = source.Renditions
            .Select(r => CatalogImageRendition.Create(image.Id, r.Size, r.Width, r.Height, r.Webp, now))
            .ToList();
        store.Add(image, renditions);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique && ex.ConstraintName == CatalogConstraints.ImageSha256)
        {
            // A parallel upload of the same bytes won after the pre-check: drop ours from the unit of work, answer with the winner.
            store.Discard(image, renditions);
            var winner = await store.FindBySha256Async(sha256, cancellationToken);
            return winner is null ? throw new InvalidOperationException("The winning image of a sha256 race was not found.", ex) : Existing(winner);
        }

        return new UploadImageResult(UploadImageResponse.For(image.Id, image.OriginalWidth, image.OriginalHeight), Created: true);
    }

    private static UploadImageResult Existing(StoredImage image) =>
        new(UploadImageResponse.For(image.Id, image.Width, image.Height), Created: false);
}

internal sealed class GetImageRenditionHandler(IImageStore store) : IQueryHandler<GetImageRenditionQuery, ImageRenditionData?>
{
    public Task<ImageRenditionData?> HandleAsync(GetImageRenditionQuery query, CancellationToken cancellationToken) =>
        store.GetRenditionAsync(query.ImageId, query.Size, cancellationToken);
}
