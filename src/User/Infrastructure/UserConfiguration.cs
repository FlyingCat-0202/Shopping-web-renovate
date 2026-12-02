using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShoppingWeb.Users.Domain;

namespace ShoppingWeb.Users.Infrastructure;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Username)
               .IsRequired()
               .HasMaxLength(50);

        builder.HasIndex(u => u.Username)
               .IsUnique();

        builder.Property(u => u.Email)
               .IsRequired()
               .HasMaxLength(150);

        builder.HasIndex(u => u.Email)
               .IsUnique();

        builder.Property(u => u.PasswordHash)
               .IsRequired()
               .HasMaxLength(256);

        builder.Property(u => u.Role)
               .IsRequired()
               .HasMaxLength(20)
               .HasDefaultValue(UserRoles.Customer);

        builder.Property(u => u.Nickname)
               .HasMaxLength(100);

        builder.Property(u => u.PhoneNumber)
               .HasMaxLength(25);

        builder.Property(u => u.AvatarUrl)
               .HasMaxLength(500);

        builder.Property(u => u.CreatedAt)
               .IsRequired();

        builder.OwnsMany(u => u.Addresses, a =>
        {
            a.ToJson();
        });
    }
}
