namespace Application.Products.Queries.GetProducts;

using System.Text.Json;
using Application.Common.DTOs;
using Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Product.Application.Common;
using ShoppingWeb.Products.Infrastructure;

public class GetProductsHandler(
    ProductDbContext dbContext,
    IDistributedCache cache,
    ILogger<GetProductsHandler> logger)
    : IRequestHandler<GetProductsQuery, PagedResult<ProductDto>>
{
    public async Task<PagedResult<ProductDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        // 1. Sanitize pagination inputs
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize < 1 ? 10 : request.PageSize;
        string? cacheKey = null;

        // 2. Try fetching from Redis versioned page cache
        try
        {
            var version = await cache.GetStringAsync(ProductCacheKeys.VersionKey, cancellationToken);
            if (string.IsNullOrEmpty(version))
            {
                version = Guid.NewGuid().ToString("N");
                await cache.SetStringAsync(
                    ProductCacheKeys.VersionKey,
                    version,
                    ProductCacheKeys.VersionCacheOptions,
                    cancellationToken);
                cacheKey = ProductCacheKeys.PageKey(version, pageNumber, pageSize);
            }
            else
            {
                cacheKey = ProductCacheKeys.PageKey(version, pageNumber, pageSize);
                byte[]? cachedData = await cache.GetAsync(cacheKey, cancellationToken);
                if (cachedData is not null && cachedData.Length > 0)
                {
                    var cachedResult = JsonSerializer.Deserialize<PagedResult<ProductDto>>(cachedData);
                    if (cachedResult is not null)
                    {
                        return cachedResult;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis cache lookup failed for products page {PageNumber} (size {PageSize}). Falling back to PostgreSQL.", pageNumber, pageSize);
        }

        // 3. Query PostgreSQL with AsNoTracking
        int totalCount = 0;
        List<ProductDto> items = [];

        try
        {
            totalCount = await dbContext.Products
                .CountAsync(p => p.IsActive, cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<ProductDto>([], pageNumber, pageSize, 0, 0);
            }

            items = await dbContext.Products
                .AsNoTracking()
                .Where(p => p.IsActive)
                .OrderBy(p => p.Name)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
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
                .ToListAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while getting products from database");
            return new PagedResult<ProductDto>([], pageNumber, pageSize, 0, 0);
        }

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        var pagedResult = new PagedResult<ProductDto>(items, pageNumber, pageSize, totalCount, totalPages);

        // 4. Save Page to Redis with 5-minute TTL
        if (cacheKey is not null)
        {
            try
            {
                var cacheOptions = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
                };

                await cache.SetStringAsync(
                    cacheKey,
                    JsonSerializer.Serialize(pagedResult),
                    cacheOptions,
                    cancellationToken
                );
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to save page result to Redis cache for key {CacheKey}.", cacheKey);
            }
        }

        return pagedResult;
    }
}
