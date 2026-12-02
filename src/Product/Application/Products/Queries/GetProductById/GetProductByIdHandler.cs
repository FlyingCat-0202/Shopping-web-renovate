namespace Application.Products.Queries.GetProductById;

using System.Text.Json;
using Application.Common.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Product.Application.Common;
using ShoppingWeb.Products.Infrastructure;

public class GetProductByIdHandler(
    ProductDbContext dbContext,
    IDistributedCache cache,
    ILogger<GetProductByIdHandler> logger)
    : IRequestHandler<GetProductByIdQuery, ProductDto?>
{
    public async Task<ProductDto?> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var cacheKey = ProductCacheKeys.ByIdKey(request.Id);

        // 1. Try fetching single item from Redis cache
        try
        {
            byte[]? cachedData = await cache.GetAsync(cacheKey, cancellationToken);
            if (cachedData is not null && cachedData.Length > 0 )
            {
                var cachedProduct = JsonSerializer.Deserialize<ProductDto>(cachedData);
                if (cachedProduct is not null)
                {
                    return cachedProduct;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis cache lookup failed for product {ProductId}. Falling back to PostgreSQL.", request.Id);
        }

        ProductDto? product;

        try
        {
            product = await dbContext.Products
                .AsNoTracking()
                .Where(p => p.Id == request.Id && p.IsActive)
                .Select(p => new ProductDto(
                    p.Id,
                    p.Name,
                    p.ImgUrl,
                    p.Description,
                    p.Price,
                    p.InStock,      
                    p.IsActive,
                    p.CategoryId
                ))
                .FirstOrDefaultAsync(cancellationToken);

            if (product is null)
            {
                return null;
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while getting product by id {ProductId}", request.Id);
            return null;
        }

        // 3. Save single item to Redis with 15-minute TTL
        try
        {
            var cacheOptions = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15)
            };

            await cache.SetStringAsync(
                cacheKey,
                JsonSerializer.Serialize(product),
                cacheOptions,
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to save product {ProductId} to Redis cache.", request.Id);
        }

        return product;
    }
}
