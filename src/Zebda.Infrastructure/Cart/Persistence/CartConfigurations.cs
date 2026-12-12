using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Domain.Cart;
using Zebda.Infrastructure.Persistence;
using CustomerCart = Zebda.Domain.Cart.Cart;

namespace Zebda.Infrastructure.Cart.Persistence;

/// <summary>05 §3.3 <c>cart.carts</c>: one row per customer (unique <c>customer_id</c>, no FK to Identity).</summary>
internal sealed class CartConfiguration : IEntityTypeConfiguration<CustomerCart>
{
    public void Configure(EntityTypeBuilder<CustomerCart> builder)
    {
        builder.ToTable("carts", Schemas.Cart);
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasIndex(c => c.CustomerId).IsUnique();

        builder.HasMany(c => c.Items).WithOne().HasForeignKey(i => i.CartId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Items).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_items");
    }
}

/// <summary>05 §3.3 <c>cart.cart_items</c>: PK (cart, variant), quantity 1–999.</summary>
internal sealed class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.ToTable("cart_items", Schemas.Cart, table =>
            table.HasCheckConstraint("ck_cart_items_quantity", $"quantity BETWEEN {CustomerCart.MinQuantity} AND {CustomerCart.MaxQuantity}"));
        builder.HasKey(i => new { i.CartId, i.VariantId });
    }
}
