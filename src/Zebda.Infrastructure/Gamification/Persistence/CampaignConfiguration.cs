using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Gamification.Persistence;

/// <summary>05 §3.6 <c>gamification.campaigns</c> (auditable, <c>xmin</c>, jsonb rules).</summary>
internal sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> builder)
    {
        builder.ToTable("campaigns", Schemas.Gamification, table =>
        {
            table.HasCheckConstraint("ck_campaigns_type", In<CampaignType>("type"));
            table.HasCheckConstraint("ck_campaigns_status", In<CampaignStatus>("status"));
            table.HasCheckConstraint("ck_campaigns_window", "starts_at < ends_at");
            table.HasCheckConstraint("ck_campaigns_priority", "priority BETWEEN 0 AND 1000");
            table.HasCheckConstraint("ck_campaigns_budget_limit", "budget_limit > 0");
            table.HasCheckConstraint("ck_campaigns_reward_cost_committed", "reward_cost_committed >= 0");
            table.HasCheckConstraint("ck_campaigns_paused_by_budget", "NOT paused_by_budget OR status = 'Paused'");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Type).HasConversion<string>().IsRequired();
        builder.Property(c => c.Name).IsRequired();
        builder.Property(c => c.Title).IsRequired();
        builder.Property(c => c.Description).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().IsRequired();
        builder.Property(c => c.Rules)
            .HasConversion(rules => CampaignRulesJson.Serialize(rules), json => CampaignRulesJson.Deserialize(json))
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Property(c => c.PausedByBudget).HasDefaultValue(false);

        // Only conditional UPDATEs of checkout and the reward jobs change the total (P5 B4, B5).
        builder.Property(c => c.RewardCostCommitted).HasDefaultValue(0L)
            .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        builder.Ignore(c => c.HasOpenRules);
        builder.HasIndex(c => c.Status);
        builder.MapXmin();
    }

    private static string In<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(v => $"'{v}'"))})";
}

/// <summary>
/// The jsonb of <c>campaigns.rules</c>: camelCase, enum names. It is read back by the same strict records, so a row this
/// code does not understand throws instead of being guessed.
/// </summary>
internal static class CampaignRulesJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Serialize(CampaignRules rules) => JsonSerializer.Serialize(rules, Options);

    public static CampaignRules Deserialize(string json) =>
        JsonSerializer.Deserialize<CampaignRules>(json, Options) ?? throw new JsonException("Campaign rules must not be null.");
}
