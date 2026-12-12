using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Application.Platform.Settings;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform.Settings;

internal sealed class AppSettingConfiguration : IEntityTypeConfiguration<AppSetting>
{
    public void Configure(EntityTypeBuilder<AppSetting> builder)
    {
        builder.ToTable("app_settings", Schemas.Platform, table =>
            table.HasCheckConstraint("ck_app_settings_key", $"key IN ({string.Join(", ", SettingKeys.All.Select(k => $"'{k}'"))})"));
        builder.HasKey(s => s.Key);
        builder.Property(s => s.Key).ValueGeneratedNever();
        builder.Property(s => s.Value).HasColumnType("jsonb").IsRequired();
        builder.MapXmin();
    }
}
