using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Cart.Application.Common.DTOs;
using ShoppingWeb.Cart.Infrastructure;

namespace ShoppingWeb.Cart.Application.Carts.Commands.AddItemToCart;

public class AddItemToCartHandler(
    CartDbContext dbContext,
    IDistributedCache cache,
    ILogger<AddItemToCartHandler> logger
) : IRequestHandler<AddItemToCartCommand, CartDto?>
{
    public async Task<CartDto?> Handle(AddItemToCartCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var cart = await dbContext.Carts
                .Include(c => c.Items)
                .FirstOrDefaultAsync(c => c.UserId == request.UserId, cancellationToken);

            if (cart is null)
            {
                cart = Domain.Cart.Create(request.UserId);
                dbContext.Carts.Add(cart);
            }

            cart.AddItem(request.ProductId, request.ProductName, request.UnitPrice, request.Quantity);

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
            logger.LogError(ex, "Error adding item to cart for user {UserId}", request.UserId);
            return null;
        }
    }
}
