using Microsoft.EntityFrameworkCore;
using Zebda.Application.Pricing;
using Zebda.Domain.Pricing;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Pricing.Persistence;

internal sealed class PromotionRepository(ZebdaDbContext dbContext) : IPromotionRepository
{
    public void Add(Promotion promotion) => dbContext.Promotions.Add(promotion);

    public Task<Promotion?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Promotions.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public void SetExpectedVersion(Promotion promotion, uint version)
    {
        var entry = dbContext.Entry(promotion);
        entry.Property(RowVersion.PropertyName).OriginalValue = version;
        entry.Property(p => p.UpdatedAt).IsModified = true;
    }
}

internal sealed class PromoCodeRepository(ZebdaDbContext dbContext) : IPromoCodeRepository
{
    public void Add(PromoCode promoCode) => dbContext.PromoCodes.Add(promoCode);

    public Task<PromoCode?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.PromoCodes.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> CodeExistsAsync(string normalizedCode, Guid? exceptId, CancellationToken cancellationToken) =>
        dbContext.PromoCodes.AnyAsync(c => c.Code == normalizedCode && (exceptId == null || c.Id != exceptId), cancellationToken);

    public void SetExpectedVersion(PromoCode promoCode, uint version)
    {
        var entry = dbContext.Entry(promoCode);
        entry.Property(RowVersion.PropertyName).OriginalValue = version;
        entry.Property(c => c.UpdatedAt).IsModified = true;
    }
}

/// <summary>Live promotions for the quote and the badges (05 §3.4 "live").</summary>
internal sealed class PromotionReader(ZebdaDbContext dbContext) : IPromotionReader
{
    public async Task<IReadOnlyList<PromotionRule>> GetLiveAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var live = await dbContext.Promotions.AsNoTracking()
            .Where(p => p.Status == MarketingStatus.Active && p.StartsAt <= now && (p.EndsAt == null || now < p.EndsAt))
            .ToListAsync(cancellationToken);
        return live.Select(p => p.ToRule()).ToList();
    }
}

internal sealed class PromoCodeReader(ZebdaDbContext dbContext) : IPromoCodeReader
{
    public async Task<PromoCodeSnapshot?> FindAsync(string code, CancellationToken cancellationToken)
    {
        var promoCode = await dbContext.PromoCodes.AsNoTracking().FirstOrDefaultAsync(c => c.Code == code, cancellationToken);
        return promoCode is null
            ? null
            : new PromoCodeSnapshot(
                promoCode.ToRule(),
                promoCode.Status,
                promoCode.StartsAt,
                promoCode.EndsAt,
                promoCode.UsageLimitTotal,
                promoCode.UsageLimitPerCustomer,
                promoCode.TimesRedeemed,
                promoCode.NewCustomersOnly);
    }

    public Task<int> CountAppliedRedemptionsAsync(Guid promoCodeId, Guid customerId, CancellationToken cancellationToken) =>
        dbContext.PromoCodeRedemptions.CountAsync(
            r => r.PromoCodeId == promoCodeId && r.CustomerId == customerId && r.Status == PromoCodeRedemptionStatus.Applied,
            cancellationToken);
}
