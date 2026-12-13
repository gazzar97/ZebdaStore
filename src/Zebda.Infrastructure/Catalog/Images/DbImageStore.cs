using Microsoft.EntityFrameworkCore;
using Zebda.Application.Catalog.Images;
using Zebda.Domain.Catalog;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Catalog.Images;

/// <summary><see cref="IImageStore"/> over PostgreSQL (D-011): metadata in <c>images</c>, WebP bytes in <c>image_renditions</c>.</summary>
internal sealed class DbImageStore(ZebdaDbContext dbContext) : IImageStore
{
    public Task<StoredImage?> FindBySha256Async(byte[] sha256, CancellationToken cancellationToken) =>
        dbContext.Images.AsNoTracking()
            .Where(i => i.Sha256 == sha256)
            .Select(i => new StoredImage(i.Id, i.OriginalWidth, i.OriginalHeight))
            .FirstOrDefaultAsync(cancellationToken);

    public void Add(CatalogImage image, IReadOnlyList<CatalogImageRendition> renditions)
    {
        dbContext.Images.Add(image);
        dbContext.ImageRenditions.AddRange(renditions);
    }

    // Renditions are not audited; only the catalog_image.create entry refers to the discarded image.
    public void Discard(CatalogImage image, IReadOnlyList<CatalogImageRendition> renditions) =>
        dbContext.DiscardAdded(image.Id, renditions.Cast<object>().Append(image));

    public async Task<ImageRenditionData?> GetRenditionAsync(Guid imageId, ImageSize size, CancellationToken cancellationToken)
    {
        var data = await dbContext.ImageRenditions.AsNoTracking()
            .Where(r => r.ImageId == imageId && r.Size == size)
            .Select(r => r.Data)
            .FirstOrDefaultAsync(cancellationToken);
        return data is null ? null : new ImageRenditionData(data);
    }

    public async Task<IReadOnlySet<Guid>> GetExistingIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        return (await dbContext.Images.AsNoTracking().Where(i => ids.Contains(i.Id)).Select(i => i.Id).ToListAsync(cancellationToken)).ToHashSet();
    }
}
