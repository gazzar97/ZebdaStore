using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Application.Pricing;
using Zebda.Domain.Pricing;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Pricing.Persistence;

internal static class PricingChecks
{
    public static string In<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(v => $"'{v}'"))})";

    public const string Window = "ends_at IS NULL OR starts_at < ends_at";

    public const string MaxDiscount = "max_discount IS NULL OR (max_discount > 0 AND discount_type = 'Percent')";
}

/// <summary>05 §3.4 <c>pricing.promotions</c> (auditable, <c>xmin</c>).</summary>
internal sealed class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("promotions", Schemas.Pricing, table =>
        {
            table.HasCheckConstraint("ck_promotions_scope", PricingChecks.In<PromotionScope>("scope"));
            table.HasCheckConstraint("ck_promotions_targets", "(scope = 'Cart') = (cardinality(target_ids) = 0)");
            table.HasCheckConstraint("ck_promotions_discount_type", PricingChecks.In<DiscountType>("discount_type"));
            table.HasCheckConstraint("ck_promotions_value", "value > 0");
            table.HasCheckConstraint("ck_promotions_min_subtotal", "min_subtotal IS NULL OR min_subtotal > 0");
            table.HasCheckConstraint("ck_promotions_max_discount", PricingChecks.MaxDiscount);
            table.HasCheckConstraint("ck_promotions_window", PricingChecks.Window);
            table.HasCheckConstraint("ck_promotions_priority", "priority BETWEEN 0 AND 1000");
            table.HasCheckConstraint("ck_promotions_status", PricingChecks.In<MarketingStatus>("status"));
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).IsRequired();
        builder.Property(p => p.Scope).HasConversion<string>().IsRequired();
        builder.Property(p => p.TargetIds).HasColumnType("uuid[]").IsRequired();
        builder.Property(p => p.DiscountType).HasConversion<string>().IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().IsRequired();
        builder.HasIndex(p => p.Status);
        builder.MapXmin();
    }
}

/// <summary>05 §3.4 <c>pricing.promo_codes</c> (auditable, <c>xmin</c>, unique <c>ux_promo_codes_code</c>).</summary>
internal sealed class PromoCodeConfiguration : IEntityTypeConfiguration<PromoCode>
{
    public void Configure(EntityTypeBuilder<PromoCode> builder)
    {
        builder.ToTable("promo_codes", Schemas.Pricing, table =>
        {
            table.HasCheckConstraint("ck_promo_codes_code", "code ~ '^[A-Z0-9]{3,20}$'");
            table.HasCheckConstraint("ck_promo_codes_discount_type", PricingChecks.In<DiscountType>("discount_type"));
            table.HasCheckConstraint("ck_promo_codes_value", "value > 0");
            table.HasCheckConstraint("ck_promo_codes_min_subtotal", "min_subtotal IS NULL OR min_subtotal > 0");
            table.HasCheckConstraint("ck_promo_codes_max_discount", PricingChecks.MaxDiscount);
            table.HasCheckConstraint("ck_promo_codes_usage_limit_total", "usage_limit_total IS NULL OR usage_limit_total BETWEEN 1 AND 1000000");
            table.HasCheckConstraint("ck_promo_codes_usage_limit_per_customer", "usage_limit_per_customer BETWEEN 1 AND 100");
            table.HasCheckConstraint("ck_promo_codes_times_redeemed", "times_redeemed >= 0");
            table.HasCheckConstraint("ck_promo_codes_window", PricingChecks.Window);
            table.HasCheckConstraint("ck_promo_codes_status", PricingChecks.In<MarketingStatus>("status"));
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Code).IsRequired();
        builder.HasIndex(c => c.Code).IsUnique().HasDatabaseName(PricingConstraints.PromoCodeCode);
        builder.Property(c => c.DiscountType).HasConversion<string>().IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().IsRequired();
        builder.Property(c => c.UsageLimitPerCustomer).HasDefaultValue(1).HasSentinel(0);

        // Only checkout's conditional UPDATE changes the counter (P4).
        builder.Property(c => c.TimesRedeemed).HasDefaultValue(0)
            .Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Ignore);
        builder.HasIndex(c => c.Status);
        builder.MapXmin();
    }
}

/// <summary>05 §3.4 <c>pricing.promo_code_redemptions</c> (created in P3, written by checkout from P4).</summary>
internal sealed class PromoCodeRedemptionConfiguration : IEntityTypeConfiguration<PromoCodeRedemption>
{
    public void Configure(EntityTypeBuilder<PromoCodeRedemption> builder)
    {
        builder.ToTable("promo_code_redemptions", Schemas.Pricing, table =>
        {
            table.HasCheckConstraint("ck_promo_code_redemptions_amount", "amount > 0");
            table.HasCheckConstraint("ck_promo_code_redemptions_status", PricingChecks.In<PromoCodeRedemptionStatus>("status"));
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Status).HasConversion<string>().IsRequired();
        builder.HasOne<PromoCode>().WithMany().HasForeignKey(r => r.PromoCodeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.PromoCodeId, r.OrderId }).IsUnique();
        builder.HasIndex(r => new { r.PromoCodeId, r.CustomerId })
            .HasFilter("status = 'Applied'")
            .HasDatabaseName("ix_promo_code_redemptions_applied");
    }
}
