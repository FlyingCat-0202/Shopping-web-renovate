using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Cart.Infrastructure;

namespace ShoppingWeb.Cart.Application.Carts.Commands.ClearCart;

public class ClearCartHandler(
    CartDbContext dbContext,
    IDistributedCache cache,
    ILogger<ClearCartHandler> logger
) : IRequestHandler<ClearCartCommand, bool>
{
    public async Task<bool> Handle(ClearCartCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var cart = await dbContext.Carts
                .Include(c => c.Items)
                .FirstOrDefaultAsync(c => c.UserId == request.UserId, cancellationToken);

            if (cart is null)
            {
                return true;
            }

            cart.Clear();
            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                await cache.RemoveAsync($"cart:user:{request.UserId}", cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to invalidate Redis cache for cart user {UserId}", request.UserId);
            }

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error clearing cart for user {UserId}", request.UserId);
            return false;
        }
    }
}
