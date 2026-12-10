using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShoppingWeb.Cart.Domain;

namespace ShoppingWeb.Cart.Infrastructure;

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.ToTable("CartItems");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Id)
               .ValueGeneratedNever();

        builder.Property(i => i.CartId)
               .IsRequired();

        builder.Property(i => i.ProductId)
               .IsRequired();

        builder.Property(i => i.ProductName)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(i => i.UnitPrice)
               .HasPrecision(18, 2)
               .IsRequired();

        builder.Property(i => i.Quantity)
               .IsRequired();

        // Avoid duplicate product rows in the same cart
        builder.HasIndex(i => new { i.CartId, i.ProductId })
               .IsUnique();
    }
}
