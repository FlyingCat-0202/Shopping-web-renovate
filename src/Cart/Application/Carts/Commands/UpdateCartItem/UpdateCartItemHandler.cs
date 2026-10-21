using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Cart.Application.Common.DTOs;
using ShoppingWeb.Cart.Infrastructure;

namespace ShoppingWeb.Cart.Application.Carts.Commands.UpdateCartItem;

public class UpdateCartItemHandler(
    CartDbContext dbContext,
    IDistributedCache cache,
    ILogger<UpdateCartItemHandler> logger
) : IRequestHandler<UpdateCartItemCommand, CartDto?>
{
    public async Task<CartDto?> Handle(UpdateCartItemCommand request, CancellationToken cancellationToken)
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

            cart.UpdateItemQuantity(request.ProductId, request.Quantity);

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
            logger.LogError(ex, "Error updating cart item for user {UserId}", request.UserId);
            return null;
        }
    }
}
