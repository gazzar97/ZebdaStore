namespace Zebda.Domain.Pricing;

/// <summary>What an automatic promotion targets (05 §3.4): the whole cart, category subtrees or products.</summary>
public enum PromotionScope
{
    Cart,
    Category,
    Product,
}

/// <summary><c>Percent</c> = basis points (1000 = 10 %); <c>Fixed</c> = piastres.</summary>
public enum DiscountType
{
    Percent,
    Fixed,
}

/// <summary>Lifecycle of promotions and promo codes (D-045): <c>Draft → Active ⇄ Paused → Ended</c>.</summary>
public enum MarketingStatus
{
    Draft,
    Active,
    Paused,
    Ended,
}

/// <summary>Source of a quote discount (06 §1.2).</summary>
public enum DiscountSource
{
    Promotion,
    PromoCode,
    GroupReward,
}

/// <summary>What the engine did with the promo code (status checks before the engine are the caller's).</summary>
public enum PromoCodeOutcome
{
    /// <summary>No code was supplied.</summary>
    None,

    Applied,

    /// <summary>Minimum subtotal not met, or nothing left to discount.</summary>
    NotApplicable,

    /// <summary>Valid and eligible, but the best combination of sources (08 §7) excludes it.</summary>
    NotCombinable,
}
