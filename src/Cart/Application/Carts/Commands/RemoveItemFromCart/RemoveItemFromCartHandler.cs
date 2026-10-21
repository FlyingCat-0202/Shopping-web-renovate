using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Cart.Application.Common.DTOs;
using ShoppingWeb.Cart.Infrastructure;

namespace ShoppingWeb.Cart.Application.Carts.Commands.RemoveItemFromCart;

public class RemoveItemFromCartHandler(
    CartDbContext dbContext,
    IDistributedCache cache,
    ILogger<RemoveItemFromCartHandler> logger
) : IRequestHandler<RemoveItemFromCartCommand, CartDto?>
{
    public async Task<CartDto?> Handle(RemoveItemFromCartCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var cart = await dbContext.Carts
                .Include(c => c.Items)
                .FirstOrDefaultAsync(c => c.UserId == request.UserId, cancellationToken);

            if (cart is null)
            {
                logger.LogWarning("Cart not found for user {UserId}", request.UserId);
                return null;
            }

            cart.RemoveItem(request.ProductId);

            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                await cache.RemoveAsync($"cart:user:{request.UserId}", cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to invalidate Redis cache for cart user {UserId}", request.UserId);
            }

            var items = cart.Items.Select(i => new CartItemDto(
                i.ProductId,
                i.ProductName,
                i.UnitPrice,
                i.Quantity,
                i.UnitPrice * i.Quantity
            )).ToList();

            return new CartDto(
                cart.Id,
                cart.UserId,
                items,
                items.Sum(i => i.SubTotal),
                cart.CreatedAt,
                cart.UpdatedAt
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error removing item from cart for user {UserId}", request.UserId);
            return null;
        }
    }
}
