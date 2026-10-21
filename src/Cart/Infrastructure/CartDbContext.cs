using Microsoft.EntityFrameworkCore;
using ShoppingWeb.Cart.Domain;

namespace ShoppingWeb.Cart.Infrastructure;

public class CartDbContext(DbContextOptions<CartDbContext> options) : DbContext(options)
{
    public DbSet<Domain.Cart> Carts => Set<Domain.Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CartConfiguration).Assembly);
    }
}
