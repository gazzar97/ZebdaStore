using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Domain.Catalog;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Catalog.Persistence;

/// <summary>docs/05 §3.2 <c>catalog.categories</c>.</summary>
internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories", Schemas.Catalog);
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).IsRequired();
        builder.HasIndex(c => new { c.ParentId, c.SortOrder });
        builder.HasIndex(c => c.Slug).IsUnique().HasFilter("slug IS NOT NULL").HasDatabaseName(CatalogConstraints.CategorySlug);
        builder.HasOne<Category>().WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CatalogImage>().WithMany().HasForeignKey(c => c.ImageId).OnDelete(DeleteBehavior.Restrict);
        builder.MapXmin();
    }
}

/// <summary>docs/05 §3.2 <c>catalog.products</c> (GIN trigram index on <c>name_normalized</c>, D-038).</summary>
internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", Schemas.Catalog);
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).IsRequired();
        builder.Property(p => p.NameNormalized).IsRequired();
        builder.HasIndex(p => p.NameNormalized)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops")
            .HasDatabaseName("ix_products_name_normalized_trgm");
        builder.HasIndex(p => new { p.IsActive, p.CreatedAt }).IsDescending(false, true);
        builder.HasOne<Category>().WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(p => p.Images).WithOne().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Images).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_images");
        builder.MapXmin();
    }
}

/// <summary>docs/05 §3.2 <c>catalog.product_variants</c>: <c>version</c> token (D-041); <c>stock_qty</c> never written on update.</summary>
internal sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("product_variants", Schemas.Catalog, table =>
        {
            table.HasCheckConstraint("ck_product_variants_price", "price > 0");
            table.HasCheckConstraint("ck_product_variants_sale_price", "sale_price IS NULL OR (sale_price > 0 AND sale_price < price)");
            table.HasCheckConstraint("ck_product_variants_sale_dates", "sale_price IS NOT NULL OR (sale_starts_at IS NULL AND sale_ends_at IS NULL)");
            table.HasCheckConstraint("ck_product_variants_sale_window", "sale_starts_at IS NULL OR sale_ends_at IS NULL OR sale_starts_at < sale_ends_at");
            table.HasCheckConstraint("ck_product_variants_stock_qty", "stock_qty >= 0");
            table.HasCheckConstraint("ck_product_variants_low_stock_threshold", "low_stock_threshold >= 0");
            table.HasCheckConstraint("ck_product_variants_max_per_order", "max_per_order BETWEEN 1 AND 999");
        });
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Name).IsRequired();
        builder.Property(v => v.Sku).IsRequired();
        builder.HasIndex(v => v.Sku).IsUnique().HasDatabaseName(CatalogConstraints.VariantSku);

        // Only the stock ledger's conditional UPDATE changes stock (docs/05 §4 rule 1).
        builder.Property(v => v.StockQty).HasDefaultValue(0).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        builder.Property(v => v.LowStockThreshold).HasDefaultValue(ProductVariant.DefaultLowStockThreshold).HasSentinel(-1);
        builder.Property(v => v.Version).HasDefaultValue(0).IsConcurrencyToken();
        builder.Ignore(v => v.StockStatus);

        builder.HasOne<Product>().WithMany().HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>docs/05 §3.2 <c>catalog.images</c> (metadata; unique <c>sha256</c> for dedupe).</summary>
internal sealed class CatalogImageConfiguration : IEntityTypeConfiguration<CatalogImage>
{
    public void Configure(EntityTypeBuilder<CatalogImage> builder)
    {
        builder.ToTable("images", Schemas.Catalog, table =>
            table.HasCheckConstraint("ck_images_source_content_type", "source_content_type IN ('image/jpeg', 'image/png', 'image/webp')"));
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.SourceContentType).IsRequired();
        builder.Property(i => i.Sha256).IsRequired();
        builder.HasIndex(i => i.Sha256).IsUnique().HasDatabaseName(CatalogConstraints.ImageSha256);
    }
}

/// <summary>docs/05 §3.2 <c>catalog.image_renditions</c> (WebP bytes; never selected by catalog queries).</summary>
internal sealed class CatalogImageRenditionConfiguration : IEntityTypeConfiguration<CatalogImageRendition>
{
    public void Configure(EntityTypeBuilder<CatalogImageRendition> builder)
    {
        builder.ToTable("image_renditions", Schemas.Catalog, table =>
            table.HasCheckConstraint("ck_image_renditions_size", "size IN ('thumb', 'medium', 'large')"));
        builder.HasKey(r => new { r.ImageId, r.Size });
        builder.Property(r => r.Size).HasConversion(size => size.ToKey(), key => ParseSize(key));
        builder.Property(r => r.Data).IsRequired();
        builder.HasOne<CatalogImage>().WithMany().HasForeignKey(r => r.ImageId).OnDelete(DeleteBehavior.Cascade);
    }

    private static ImageSize ParseSize(string key) =>
        ImageSizes.TryParse(key, out var size) ? size : throw new InvalidOperationException($"Unknown image size '{key}'.");
}

/// <summary>docs/05 §3.2 <c>catalog.product_images</c>.</summary>
internal sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("product_images", Schemas.Catalog);
        builder.HasKey(i => new { i.ProductId, i.ImageId });
        builder.HasIndex(i => i.ImageId);
        builder.HasOne<CatalogImage>().WithMany().HasForeignKey(i => i.ImageId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>docs/05 §3.2 <c>catalog.stock_movements</c> (append-only).</summary>
internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements", Schemas.Catalog, table =>
        {
            table.HasCheckConstraint("ck_stock_movements_delta", "delta <> 0");
            table.HasCheckConstraint(
                "ck_stock_movements_reason",
                "reason IN ('Restock', 'Damaged', 'Correction', 'Other', 'OrderPlaced', 'OrderCancelled', 'OrderReturned')");
        });
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Reason).HasConversion<string>().IsRequired();
        builder.HasIndex(m => new { m.VariantId, m.CreatedAt }).IsDescending(false, true);
        builder.HasIndex(m => new { m.ReferenceId, m.VariantId, m.Reason })
            .IsUnique()
            .HasFilter("reference_id IS NOT NULL")
            .HasDatabaseName("ux_stock_movements_order_variant_reason");
        builder.HasIndex(m => m.IdempotencyKey)
            .IsUnique()
            .HasFilter("idempotency_key IS NOT NULL")
            .HasDatabaseName(CatalogConstraints.StockMovementKey);
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(m => m.VariantId).OnDelete(DeleteBehavior.Restrict);
    }
}
