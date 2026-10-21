using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Cart.Application.Common.DTOs;
using ShoppingWeb.Cart.Infrastructure;
using System.Text.Json;

namespace ShoppingWeb.Cart.Application.Carts.Queries.GetCartByUserId;

public class GetCartByUserIdHandler(
    CartDbContext dbContext,
    IDistributedCache cache,
    ILogger<GetCartByUserIdHandler> logger
) : IRequestHandler<GetCartByUserIdQuery, CartDto>
{
    public async Task<CartDto> Handle(GetCartByUserIdQuery request, CancellationToken cancellationToken)
    {
        var cacheKey = $"cart:user:{request.UserId}";

        try
        {
            var cached = await cache.GetStringAsync(cacheKey, cancellationToken);
            if (!string.IsNullOrEmpty(cached))
            {
                var cachedDto = JsonSerializer.Deserialize<CartDto>(cached);
                if (cachedDto is not null)
                {
                    return cachedDto;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read cache for user {UserId} cart.", request.UserId);
        }

        try
        {
            var cart = await dbContext.Carts
                .AsNoTracking()
                .Include(c => c.Items)
                .FirstOrDefaultAsync(c => c.UserId == request.UserId, cancellationToken);

            if (cart is null)
            {
                return new CartDto(
                    Guid.Empty,
                    request.UserId,
                    [],
                    0,
                    DateTime.UtcNow,
                    null
                );
            }

            var items = cart.Items.Select(i => new CartItemDto(
                i.ProductId,
                i.ProductName,
                i.UnitPrice,
                i.Quantity,
                i.UnitPrice * i.Quantity
            )).ToList();

            var cartDto = new CartDto(
                cart.Id,
                cart.UserId,
                items,
                items.Sum(i => i.SubTotal),
                cart.CreatedAt,
                cart.UpdatedAt
            );

            try
            {
                var options = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
                };
                await cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(cartDto), options, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to cache cart for user {UserId}.", request.UserId);
            }

            return cartDto;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while fetching cart for user {UserId}", request.UserId);
            return new CartDto(Guid.Empty, request.UserId, [], 0, DateTime.UtcNow, null);
        }
    }
}
