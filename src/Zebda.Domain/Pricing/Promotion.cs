using Zebda.Domain.Common;

namespace Zebda.Domain.Pricing;

/// <summary>An automatic promotion (<c>pricing.promotions</c>, auditable, 05 §3.4). New promotions start <c>Draft</c>.</summary>
public sealed class Promotion : Entity, IAuditable
{
    private Promotion()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public PromotionScope Scope { get; private set; }

    /// <summary>Product ids (<c>Product</c>) or category ids (<c>Category</c>); empty for <c>Cart</c>.</summary>
    public Guid[] TargetIds { get; private set; } = [];

    public DiscountType DiscountType { get; private set; }

    public long Value { get; private set; }

    public long? MinSubtotal { get; private set; }

    public long? MaxDiscount { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset? EndsAt { get; private set; }

    public int Priority { get; private set; }

    public bool IsStackable { get; private set; }

    public MarketingStatus Status { get; private set; }

    public Guid CreatedByAdminId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Result<Promotion> Create(PromotionValues values, Guid createdByAdminId, DateTimeOffset now)
    {
        var errors = MarketingRules.ValidatePromotion(values);
        if (errors.Count > 0)
        {
            return PricingErrors.Fields(errors);
        }

        var promotion = new Promotion { Status = MarketingStatus.Draft, CreatedByAdminId = createdByAdminId, CreatedAt = now };
        promotion.Apply(values, now);
        return promotion;
    }

    /// <summary>Allowed in <c>Draft</c>, <c>Active</c> and <c>Paused</c>; <c>Ended</c> → <c>pricing.not_editable</c>.</summary>
    public Result Update(PromotionValues values, DateTimeOffset now)
    {
        if (Status == MarketingStatus.Ended)
        {
            return PricingErrors.NotEditable;
        }

        var errors = MarketingRules.ValidatePromotion(values);
        if (errors.Count > 0)
        {
            return PricingErrors.Fields(errors);
        }

        Apply(values, now);
        return Result.Success();
    }

    /// <returns><c>true</c> when the status changed.</returns>
    public Result<bool> Activate(DateTimeOffset now) => Transition(MarketingLifecycle.Activate(Status), now);

    /// <returns><c>true</c> when the status changed.</returns>
    public Result<bool> Pause(DateTimeOffset now) => Transition(MarketingLifecycle.Pause(Status), now);

    /// <returns><c>true</c> when the status changed.</returns>
    public Result<bool> End(DateTimeOffset now) => Transition(MarketingLifecycle.End(Status), now);

    public bool IsLive(DateTimeOffset now) => MarketingLifecycle.IsLive(Status, StartsAt, EndsAt, now);

    public PromotionRule ToRule() =>
        new(Id, Name, Scope, TargetIds, DiscountType, Value, MinSubtotal, MaxDiscount, Priority, IsStackable);

    private Result<bool> Transition(Result<MarketingStatus> next, DateTimeOffset now)
    {
        if (next.IsFailure)
        {
            return next.Error;
        }

        if (next.Value == Status)
        {
            return false;
        }

        Status = next.Value;
        UpdatedAt = now;
        return true;
    }

    private void Apply(PromotionValues values, DateTimeOffset now)
    {
        Name = MarketingRules.NormalizeName(values.Name);
        Scope = values.Scope;
        TargetIds = [.. values.TargetIds];
        DiscountType = values.DiscountType;
        Value = values.Value;
        MinSubtotal = values.MinSubtotal;
        MaxDiscount = values.MaxDiscount;
        StartsAt = values.StartsAt;
        EndsAt = values.EndsAt;
        Priority = values.Priority;
        IsStackable = values.IsStackable;
        UpdatedAt = now;
    }
}
