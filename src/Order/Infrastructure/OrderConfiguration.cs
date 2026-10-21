using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShoppingWeb.Ordering.Domain;

namespace ShoppingWeb.Ordering.Infrastructure;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasKey(o => o.Id);

        builder.Property(o => o.UserId)
               .IsRequired();

        builder.HasIndex(o => o.UserId);

        builder.Property(p => p.CreatedAt)
               .IsRequired();

        builder.Property(p => p.Total)
               .HasDefaultValue(0);

        builder.Property(p => p.Status)
               .IsRequired();
    }
}
