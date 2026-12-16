using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity.Persistence;

internal static class IdentityConversions
{
    public static readonly ValueConverter<DevicePlatform, string> Platform = new(
        v => v == DevicePlatform.Ios ? "iOS" : v.ToString(),
        v => v == "iOS" ? DevicePlatform.Ios : Enum.Parse<DevicePlatform>(v));

    public static string CheckIn(string column, params string[] values) =>
        $"{column} IN ({string.Join(", ", values.Select(v => $"'{v}'"))})";
}

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers", Schemas.Identity, table =>
        {
            table.HasCheckConstraint("ck_customers_status", IdentityConversions.CheckIn("status", Enum.GetNames<CustomerStatus>()));
            table.HasCheckConstraint("ck_customers_signup_channel", IdentityConversions.CheckIn("signup_channel", Enum.GetNames<SignupChannel>()));
            table.HasCheckConstraint("ck_customers_verified", "is_verified = (verified_at IS NOT NULL)");
            table.HasCheckConstraint("ck_customers_password_set", "(password_hash IS NULL) = (password_set_at IS NULL)");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.PhoneE164).HasColumnName("phone_e164").IsRequired();
        builder.HasIndex(c => c.PhoneE164).IsUnique();
        builder.Property(c => c.Status).HasConversion<string>().IsRequired();
        builder.Property(c => c.SignupChannel).HasConversion<string>().IsRequired();
        builder.HasIndex(c => new { c.Status, c.DeletionRequestedAt });
        builder.Property(c => c.IsVerified).HasDefaultValue(false);
        builder.Property(c => c.FailedLoginCount).HasDefaultValue(0);

        builder.HasMany(c => c.Addresses).WithOne().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Devices).WithOne().HasForeignKey(d => d.CustomerId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Addresses).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(c => c.Devices).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(c => c.DomainEvents);
        builder.Ignore(c => c.ProfileComplete);
        builder.Ignore(c => c.PasswordSet);
        builder.Ignore(c => c.DefaultAddress);
    }
}

internal sealed class CustomerAddressConfiguration : IEntityTypeConfiguration<CustomerAddress>
{
    public void Configure(EntityTypeBuilder<CustomerAddress> builder)
    {
        builder.ToTable("customer_addresses", Schemas.Identity, table =>
            table.HasCheckConstraint("ck_customer_addresses_coordinates", "(latitude IS NULL) = (longitude IS NULL)"));
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Label).IsRequired();
        builder.Property(a => a.Governorate).IsRequired();
        builder.Property(a => a.CityArea).IsRequired();
        builder.Property(a => a.Street).IsRequired();
        builder.Property(a => a.Latitude).HasPrecision(9, 6);
        builder.Property(a => a.Longitude).HasPrecision(9, 6);
        builder.HasIndex(a => a.CustomerId);
        builder.HasIndex(a => a.CustomerId, "ux_customer_addresses_default").IsUnique().HasFilter("is_default").HasDatabaseName("ux_customer_addresses_default");
    }
}

internal sealed class CustomerDeviceConfiguration : IEntityTypeConfiguration<CustomerDevice>
{
    public void Configure(EntityTypeBuilder<CustomerDevice> builder)
    {
        builder.ToTable("customer_devices", Schemas.Identity, table =>
            table.HasCheckConstraint("ck_customer_devices_platform", "platform IN ('Android', 'iOS', 'Web')"));
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.DeviceIdHash).IsRequired();
        builder.Property(d => d.Platform).HasConversion(IdentityConversions.Platform).IsRequired();
        builder.HasIndex(d => new { d.CustomerId, d.DeviceIdHash }).IsUnique();
        builder.HasIndex(d => d.DeviceIdHash);
        builder.HasIndex(d => d.FcmToken);
    }
}

internal sealed class OtpChallengeConfiguration : IEntityTypeConfiguration<OtpChallenge>
{
    public void Configure(EntityTypeBuilder<OtpChallenge> builder)
    {
        builder.ToTable("otp_challenges", Schemas.Identity);
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.PhoneE164).HasColumnName("phone_e164").IsRequired();
        builder.Property(c => c.CodeHash).IsRequired();
        builder.Property(c => c.Attempts).HasDefaultValue(0);
        builder.Property(c => c.RequestIp)
            .HasColumnType("inet")
            .HasConversion(v => IPAddress.Parse(v!), v => v.ToString());
        builder.HasIndex(c => new { c.PhoneE164, c.CreatedAt });
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens", Schemas.Identity);
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.TokenHash).IsRequired();
        builder.Property(t => t.DeviceId).IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.FamilyId);
        builder.HasOne<Customer>().WithMany().HasForeignKey(t => t.CustomerId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(t => t.WasRotated);
    }
}
