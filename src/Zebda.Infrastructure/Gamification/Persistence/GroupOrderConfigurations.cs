using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Gamification.Groups;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Gamification.Persistence;

internal static class GamificationChecks
{
    public static string In<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(v => $"'{v}'"))})";
}

/// <summary>05 §3.6 <c>gamification.group_orders</c> (<c>xmin</c>, two jsonb columns; not auditable).</summary>
internal sealed class GroupOrderConfiguration : IEntityTypeConfiguration<GroupOrder>
{
    public void Configure(EntityTypeBuilder<GroupOrder> builder)
    {
        builder.ToTable("group_orders", Schemas.Gamification, table =>
        {
            table.HasCheckConstraint("ck_group_orders_status", GamificationChecks.In<GroupOrderStatus>("status"));
            table.HasCheckConstraint("ck_group_orders_expires_at", "expires_at > created_at");
            table.HasCheckConstraint("ck_group_orders_order_id", "(status = 'CheckedOut') = (order_id IS NOT NULL)");
            table.HasCheckConstraint("ck_group_orders_closed_at", "(status = 'Open') = (closed_at IS NULL)");
        });
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.Property(g => g.RulesSnapshot)
            .HasConversion(rules => CampaignRulesJson.Serialize(rules), json => CampaignRulesJson.Deserialize(json))
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Property(g => g.InviteCode).IsRequired();
        builder.Property(g => g.Status).HasConversion<string>().IsRequired();
        builder.Property(g => g.TemplateItems)
            .HasConversion(
                items => TemplateItemsJson.Serialize(items!),
                json => TemplateItemsJson.Deserialize(json),
                new ValueComparer<IReadOnlyList<TemplateItem>>(
                    (a, b) => ReferenceEquals(a, b) || (a != null && b != null && a.SequenceEqual(b)),
                    items => items.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
                    items => items))
            .HasColumnType("jsonb");
        builder.Property(g => g.FlaggedSuspicious).HasDefaultValue(false);
        builder.Ignore(g => g.ActiveMemberCount);

        builder.HasOne<Campaign>().WithMany().HasForeignKey(g => g.CampaignId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(g => g.Members).WithOne().HasForeignKey(m => m.GroupOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(g => g.Members).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_members");
        builder.HasMany(g => g.Items).WithOne().HasForeignKey(i => i.GroupOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(g => g.Items).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_items");

        builder.HasIndex(g => g.InviteCode).IsUnique().HasDatabaseName("ux_group_orders_invite_code");
        builder.HasIndex(g => new { g.Status, g.ExpiresAt });
        builder.HasIndex(g => new { g.OrganiserId, g.CreatedAt });
        builder.HasIndex(g => new { g.OrganiserId, g.CampaignId })
            .IsUnique()
            .HasFilter("status = 'Open'")
            .HasDatabaseName("ux_group_orders_open_organiser_campaign");
        builder.HasIndex(g => g.OrderId).IsUnique().HasFilter("order_id IS NOT NULL").HasDatabaseName("ux_group_orders_order_id");
        builder.MapXmin();
    }
}

/// <summary>05 §3.6 <c>gamification.group_order_members</c>.</summary>
internal sealed class GroupOrderMemberConfiguration : IEntityTypeConfiguration<GroupOrderMember>
{
    public void Configure(EntityTypeBuilder<GroupOrderMember> builder)
    {
        builder.ToTable("group_order_members", Schemas.Gamification, table =>
        {
            table.HasCheckConstraint("ck_group_order_members_role", GamificationChecks.In<GroupMemberRole>("role"));
            table.HasCheckConstraint("ck_group_order_members_joined_via", GamificationChecks.In<JoinChannel>("joined_via"));
            table.HasCheckConstraint("ck_group_order_members_status", GamificationChecks.In<GroupMemberStatus>("status"));
            table.HasCheckConstraint("ck_group_order_members_qualification_status", GamificationChecks.In<QualificationStatus>("qualification_status"));
            table.HasCheckConstraint("ck_group_order_members_disqualification_reason", GamificationChecks.In<DisqualificationReason>("disqualification_reason"));

            // IS NOT DISTINCT FROM: with "=", an unknown status would let any reason pass.
            table.HasCheckConstraint(
                "ck_group_order_members_reason_set", "(qualification_status IS NOT DISTINCT FROM 'NotQualified') = (disqualification_reason IS NOT NULL)");
            table.HasCheckConstraint("ck_group_order_members_left_at", "(status = 'Active') = (left_at IS NULL)");
        });
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Role).HasConversion<string>().IsRequired();
        builder.Property(m => m.JoinedVia).HasConversion<string>().IsRequired();
        builder.Property(m => m.Status).HasConversion<string>().IsRequired();
        builder.Property(m => m.QualificationStatus).HasConversion<string>();
        builder.Property(m => m.DisqualificationReason).HasConversion<string>();

        builder.HasIndex(m => new { m.GroupOrderId, m.CustomerId }).IsUnique().HasDatabaseName("ux_group_order_members_group_customer");
        builder.HasIndex(m => new { m.CustomerId, m.Status });
        builder.HasIndex(m => new { m.JoinIp, m.JoinedAt });
    }
}

/// <summary>05 §3.6 <c>gamification.group_order_items</c>: PK (member, variant), quantity 1–999.</summary>
internal sealed class GroupOrderItemConfiguration : IEntityTypeConfiguration<GroupOrderItem>
{
    public void Configure(EntityTypeBuilder<GroupOrderItem> builder)
    {
        builder.ToTable("group_order_items", Schemas.Gamification, table =>
            table.HasCheckConstraint("ck_group_order_items_quantity", $"quantity BETWEEN {GroupOrder.MinQuantity} AND {GroupOrder.MaxQuantity}"));
        builder.HasKey(i => new { i.MemberId, i.VariantId });
        builder.HasOne<GroupOrderMember>().WithMany().HasForeignKey(i => i.MemberId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(i => i.GroupOrderId);
    }
}

/// <summary>05 §3.6 <c>gamification.campaign_rewards</c>.</summary>
internal sealed class CampaignRewardConfiguration : IEntityTypeConfiguration<CampaignReward>
{
    public void Configure(EntityTypeBuilder<CampaignReward> builder)
    {
        builder.ToTable("campaign_rewards", Schemas.Gamification, table =>
        {
            table.HasCheckConstraint("ck_campaign_rewards_beneficiary_role", GamificationChecks.In<BeneficiaryRole>("beneficiary_role"));
            table.HasCheckConstraint("ck_campaign_rewards_reward_kind", GamificationChecks.In<RewardKind>("reward_kind"));
            table.HasCheckConstraint("ck_campaign_rewards_amount", "amount > 0");
            table.HasCheckConstraint("ck_campaign_rewards_status", GamificationChecks.In<CampaignRewardStatus>("status"));
            table.HasCheckConstraint("ck_campaign_rewards_tier_reached", "tier_reached >= 0");
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.BeneficiaryRole).HasConversion<string>().IsRequired();
        builder.Property(r => r.RewardKind).HasConversion<string>().IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().IsRequired();

        builder.HasOne<Campaign>().WithMany().HasForeignKey(r => r.CampaignId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GroupOrder>().WithMany().HasForeignKey(r => r.GroupOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.GroupOrderId, r.BeneficiaryCustomerId, r.BeneficiaryRole })
            .IsUnique()
            .HasDatabaseName("ux_campaign_rewards_group_beneficiary");
        builder.HasIndex(r => r.OrderId);
        builder.HasIndex(r => new { r.CampaignId, r.Status });
    }
}

/// <summary>05 §3.6 <c>gamification.gamification_events</c>: append-only, no foreign keys.</summary>
internal sealed class GamificationEventConfiguration : IEntityTypeConfiguration<GamificationEvent>
{
    public void Configure(EntityTypeBuilder<GamificationEvent> builder)
    {
        builder.ToTable("gamification_events", Schemas.Gamification, table =>
            table.HasCheckConstraint("ck_gamification_events_type", GamificationChecks.In<GamificationEventType>("type")));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Type).HasConversion<string>().IsRequired();
        builder.Property(e => e.Data).HasColumnType("jsonb").IsRequired();
        builder.HasIndex(e => new { e.CampaignId, e.CreatedAt });
    }
}

/// <summary>The jsonb of <c>group_orders.template_items</c>, read as strictly as the rules (<see cref="CampaignRulesJson"/>).</summary>
internal static class TemplateItemsJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
    };

    public static string Serialize(IReadOnlyList<TemplateItem> items) => JsonSerializer.Serialize(items, Options);

    public static IReadOnlyList<TemplateItem> Deserialize(string json) =>
        JsonSerializer.Deserialize<IReadOnlyList<TemplateItem>>(json, Options) ?? throw new JsonException("Template items must not be null.");
}
