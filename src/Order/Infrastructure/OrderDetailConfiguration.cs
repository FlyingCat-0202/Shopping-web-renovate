using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShoppingWeb.Ordering.Domain;
namespace ShoppingWeb.Ordering.Infrastructure;

public class OrderDetailConfiguration : IEntityTypeConfiguration<OrderDetail>
{
    public void Configure(EntityTypeBuilder<OrderDetail> builder)
    {
        builder.HasKey(od => new { od.OrderId, od.ProductId });

        builder.Property(p => p.Quantity)
               .HasDefaultValue(0)
               .IsRequired();

        builder.Property(p => p.UnitPrice)
               .IsRequired()
               .HasPrecision(18, 2);

        builder.Property(p => p.ProductName)
               .IsRequired();

        builder.HasOne(p => p.Order)
               .WithMany(p => p.OrderDetails)
               .HasForeignKey(p => p.OrderId)
               .OnDelete(DeleteBehavior.Cascade);
               
    }
}
