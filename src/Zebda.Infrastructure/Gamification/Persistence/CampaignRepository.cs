using Microsoft.EntityFrameworkCore;
using Zebda.Application.Gamification;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Gamification.Persistence;

internal sealed class CampaignRepository(ZebdaDbContext dbContext) : ICampaignRepository
{
    public void Add(Campaign campaign) => dbContext.Campaigns.Add(campaign);

    public Task<Campaign?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Campaigns.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<Campaign?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Campaign status changes lock the campaign row inside a transaction.");
        }

        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM gamification.campaigns WHERE id = {id} FOR UPDATE", cancellationToken);
        return await GetByIdAsync(id, cancellationToken);
    }

    public void SetExpectedVersion(Campaign campaign, uint version)
    {
        var entry = dbContext.Entry(campaign);
        entry.Property(RowVersion.PropertyName).OriginalValue = version;
        entry.Property(c => c.UpdatedAt).IsModified = true;
    }
}
