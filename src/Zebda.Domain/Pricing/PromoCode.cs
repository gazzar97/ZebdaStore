using Zebda.Domain.Common;

namespace Zebda.Domain.Pricing;

/// <summary>
/// A promo code (<c>pricing.promo_codes</c>, auditable, 05 §3.4). The code is stored normalised (upper-case) and can
/// change only while <c>Draft</c>; <see cref="TimesRedeemed"/> is incremented by checkout (P4).
/// </summary>
public sealed class PromoCode : Entity, IAuditable
{
    private PromoCode()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public DiscountType DiscountType { get; private set; }

    public long Value { get; private set; }

    public long? MinSubtotal { get; private set; }

    public long? MaxDiscount { get; private set; }

    public int? UsageLimitTotal { get; private set; }

    public int UsageLimitPerCustomer { get; private set; }

    public int TimesRedeemed { get; private set; }

    public bool NewCustomersOnly { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset? EndsAt { get; private set; }

    public bool IsStackable { get; private set; }

    public MarketingStatus Status { get; private set; }

    public Guid CreatedByAdminId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <param name="code">A valid code (normalised here); the caller generates one when the request has none.</param>
    public static Result<PromoCode> Create(PromoCodeValues values, string code, Guid createdByAdminId, DateTimeOffset now)
    {
        var errors = MarketingRules.ValidatePromoCode(values with { Code = code });
        if (errors.Count > 0)
        {
            return PricingErrors.Fields(errors);
        }

        var promoCode = new PromoCode
        {
            Code = PromoCodeFormat.Normalize(code)!,
            Status = MarketingStatus.Draft,
            CreatedByAdminId = createdByAdminId,
            CreatedAt = now,
        };
        promoCode.Apply(values, now);
        return promoCode;
    }

    /// <summary>
    /// Allowed except in <c>Ended</c> (<c>pricing.not_editable</c>); a different <c>code</c> only while <c>Draft</c>
    /// (<c>pricing.not_editable</c>); a <c>null</c> code keeps the current one.
    /// </summary>
    public Result Update(PromoCodeValues values, DateTimeOffset now)
    {
        if (Status == MarketingStatus.Ended)
        {
            return PricingErrors.NotEditable;
        }

        var errors = MarketingRules.ValidatePromoCode(values);
        if (errors.Count > 0)
        {
            return PricingErrors.Fields(errors);
        }

        var code = values.Code is null ? Code : PromoCodeFormat.Normalize(values.Code)!;
        if (code != Code)
        {
            var changed = ChangeCode(code, now);
            if (changed.IsFailure)
            {
                return changed;
            }
        }

        Apply(values, now);
        return Result.Success();
    }

    /// <summary>Only while <c>Draft</c>.</summary>
    public Result ChangeCode(string code, DateTimeOffset now)
    {
        if (Status != MarketingStatus.Draft)
        {
            return PricingErrors.NotEditable;
        }

        var normalized = PromoCodeFormat.Normalize(code);
        if (normalized is null)
        {
            return PricingErrors.Fields([new FieldError("code", MarketingRules.CodeMessage)]);
        }

        Code = normalized;
        UpdatedAt = now;
        return Result.Success();
    }

    public Result<bool> Activate(DateTimeOffset now) => Transition(MarketingLifecycle.Activate(Status), now);

    public Result<bool> Pause(DateTimeOffset now) => Transition(MarketingLifecycle.Pause(Status), now);

    public Result<bool> End(DateTimeOffset now) => Transition(MarketingLifecycle.End(Status), now);

    public bool IsLive(DateTimeOffset now) => MarketingLifecycle.IsLive(Status, StartsAt, EndsAt, now);

    public PromoCodeRule ToRule() => new(Id, Code, DiscountType, Value, MinSubtotal, MaxDiscount, IsStackable);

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

    private void Apply(PromoCodeValues values, DateTimeOffset now)
    {
        DiscountType = values.DiscountType;
        Value = values.Value;
        MinSubtotal = values.MinSubtotal;
        MaxDiscount = values.MaxDiscount;
        UsageLimitTotal = values.UsageLimitTotal;
        UsageLimitPerCustomer = values.UsageLimitPerCustomer;
        NewCustomersOnly = values.NewCustomersOnly;
        StartsAt = values.StartsAt;
        EndsAt = values.EndsAt;
        IsStackable = values.IsStackable;
        UpdatedAt = now;
    }
}

/// <summary>Status of a redemption.</summary>
public enum PromoCodeRedemptionStatus
{
    Applied,
    Reversed,
}

/// <summary>A use of a promo code by an order (<c>pricing.promo_code_redemptions</c>; written by checkout from P4, not audited).</summary>
public sealed class PromoCodeRedemption : Entity
{
    private PromoCodeRedemption()
    {
    }

    public Guid PromoCodeId { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid OrderId { get; private set; }

    public long Amount { get; private set; }

    public PromoCodeRedemptionStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static PromoCodeRedemption Create(Guid promoCodeId, Guid customerId, Guid orderId, long amount, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        return new PromoCodeRedemption
        {
            PromoCodeId = promoCodeId,
            CustomerId = customerId,
            OrderId = orderId,
            Amount = amount,
            Status = PromoCodeRedemptionStatus.Applied,
            CreatedAt = now,
        };
    }
}
