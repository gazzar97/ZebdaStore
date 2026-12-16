using Zebda.Application.Common;
using Zebda.Application.Pricing.Admin;
using Zebda.Domain.Pricing;

namespace Zebda.Application.Pricing;

/// <summary>Database constraint names the pricing handlers map to business errors.</summary>
public static class PricingConstraints
{
    public const string PromoCodeCode = "ux_promo_codes_code";
}

/// <summary>Live promotions (05 §3.4: <c>Active</c> and inside their window at <c>now</c>), no tracking.</summary>
public interface IPromotionReader
{
    Task<IReadOnlyList<PromotionRule>> GetLiveAsync(DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>A promo code as the quote needs it (no tracking).</summary>
public sealed record PromoCodeSnapshot(
    PromoCodeRule Rule,
    MarketingStatus Status,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    int? UsageLimitTotal,
    int UsageLimitPerCustomer,
    int TimesRedeemed,
    bool NewCustomersOnly);

/// <summary>Promo-code lookups and usage counts for the quote (read-only; checkout re-checks in P4).</summary>
public interface IPromoCodeReader
{
    /// <param name="code">Normalised code.</param>
    Task<PromoCodeSnapshot?> FindAsync(string code, CancellationToken cancellationToken);

    /// <summary>Redemptions of the code by the customer with status <c>Applied</c>.</summary>
    Task<int> CountAppliedRedemptionsAsync(Guid promoCodeId, Guid customerId, CancellationToken cancellationToken);
}

public interface IPromotionRepository
{
    void Add(Promotion promotion);

    Task<Promotion?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Sets the row version (<c>xmin</c>) the update must match (<c>If-Match</c>).</summary>
    void SetExpectedVersion(Promotion promotion, uint version);
}

public interface IPromoCodeRepository
{
    void Add(PromoCode promoCode);

    Task<PromoCode?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Codes are stored upper-case, so the check is case-insensitive.</summary>
    Task<bool> CodeExistsAsync(string normalizedCode, Guid? exceptId, CancellationToken cancellationToken);

    void SetExpectedVersion(PromoCode promoCode, uint version);
}

/// <summary>Read models of single admin resources with their <c>ETag</c> version (no tracking).</summary>
public interface IPricingAdminReader
{
    Task<Versioned<PromotionResponse>?> GetPromotionAsync(Guid id, CancellationToken cancellationToken);

    Task<Versioned<PromoCodeResponse>?> GetPromoCodeAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Random promo codes: 8 characters of <see cref="PromoCodeFormat.GeneratedAlphabet"/>.</summary>
public interface IPromoCodeGenerator
{
    string Generate();
}

/// <summary>Redemption writes outside checkout (05 §3.4 "Reverse").</summary>
public interface IPromoRedemptionWriter
{
    /// <summary>
    /// Needs a transaction: <c>UPDATE promo_code_redemptions SET status = 'Reversed' WHERE order_id = @id AND status = 'Applied'
    /// RETURNING promo_code_id</c>, then <c>times_redeemed − 1</c> (<c>WHERE times_redeemed &gt; 0</c>) for each returned code.
    /// </summary>
    /// <returns>The number of reversed redemptions (0 = already reversed or none).</returns>
    Task<int> ReverseForOrderAsync(Guid orderId, CancellationToken cancellationToken);
}
