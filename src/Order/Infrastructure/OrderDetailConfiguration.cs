using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShoppingWeb.Ordering.Domain;

namespace ShoppingWeb.Ordering.Infrastructure;

public class OrderDetailConfiguration : IEntityTypeConfiguration<OrderDetail>
{
    public void Configure(EntityTypeBuilder<OrderDetail> builder)
    {
        builder.ToTable("OrderDetails");

        builder.HasKey(od => od.Id);

        builder.Property(od => od.Id)
               .ValueGeneratedNever()
               .IsRequired();

        builder.Property(od => od.OrderId)
               .IsRequired();

        builder.Property(od => od.ProductId)
               .IsRequired();

        builder.Property(od => od.ProductName)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(od => od.Quantity)
               .HasDefaultValue(1)
               .IsRequired();

        builder.Property(od => od.UnitPrice)
               .IsRequired()
               .HasPrecision(18, 2);

        builder.Property(od => od.IsActive)
               .IsRequired();

        builder.HasOne(od => od.Order)
               .WithMany(o => o.OrderDetails)
               .HasForeignKey(od => od.OrderId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(od => od.OrderId);
        builder.HasIndex(od => new { od.OrderId, od.ProductId });
    }
}
