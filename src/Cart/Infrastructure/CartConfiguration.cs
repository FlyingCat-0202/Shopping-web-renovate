using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShoppingWeb.Cart.Domain;

namespace ShoppingWeb.Cart.Infrastructure;

public class CartConfiguration : IEntityTypeConfiguration<Domain.Cart>
{
    public void Configure(EntityTypeBuilder<Domain.Cart> builder)
    {
        builder.ToTable("Carts");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.UserId)
               .IsRequired();

        // Each user has only 1 cart, each cart belongs to 1 user
        builder.HasIndex(c => c.UserId)
               .IsUnique();

        builder.Property(c => c.CreatedAt)
               .IsRequired();

        builder.HasMany(c => c.Items)
               .WithOne(i => i.Cart)
               .HasForeignKey(i => i.CartId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
