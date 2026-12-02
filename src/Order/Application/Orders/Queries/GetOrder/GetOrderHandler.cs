using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Ordering.Application.Common;
using ShoppingWeb.Ordering.Application.Common.DTOs;
using ShoppingWeb.Ordering.Application.Common.Models;
using ShoppingWeb.Ordering.Infrastructure;
using System.Text.Json;

namespace ShoppingWeb.Ordering.Application.Orders.Queries.GetOrder;

public class GetOrderHandler(
    OrderDbContext dbContext,
    ILogger<GetOrderHandler> logger,
    IDistributedCache cache
) : IRequestHandler<GetOrderQuery, PageResult<OrderDTO>>
{
    public async Task<PageResult<OrderDTO>> Handle(GetOrderQuery request, CancellationToken cancellationToken)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize <= 0 ? 10 : request.PageSize;
        string? cacheKey = null;

        try
        {
            cacheKey = await OrderCache.GetAllPageKeyAsync(cache, pageNumber, pageSize, cancellationToken);
            byte[]? cachedData = await cache.GetAsync(cacheKey, cancellationToken);
            if (cachedData is not null && cachedData.Length > 0)
            {
                var cacheResult = JsonSerializer.Deserialize<PageResult<OrderDTO>>(cachedData);
                if (cacheResult is not null)
                {
                    return cacheResult;
                }
            }
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to get cache order page {PageNumber} and size {PageSize}", pageNumber, pageSize);
        }

        int totalCount = 0;
        List<OrderDTO> items = [];

        try
        {
            totalCount = await dbContext.Orders.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PageResult<OrderDTO>([], pageSize, pageNumber, 0, 0);
            }

            items = await dbContext.Orders
                                    .AsNoTracking()
                                    .OrderByDescending(o => o.CreatedAt)
                                    .Skip((pageNumber - 1) * pageSize)
                                    .Take(pageSize)
                                    .Select(o => new OrderDTO(
                                            o.Id,
                                            o.UserId,
                                            o.CreatedAt,
                                            o.Total,
                                            o.Status,
                                            o.OrderDetails
                                            .Select(od => new ProductInOrderDTO(
                                                od.ProductId,
                                                od.ProductName,
                                                od.UnitPrice,
                                                od.Quantity,
                                                od.UnitPrice * od.Quantity
                                            )).ToList()
                                        ))
                                    .ToListAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while getting orders");
            return new PageResult<OrderDTO>([], pageSize, pageNumber, 0, 0);
        }

        var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);
        var pageResult = new PageResult<OrderDTO>(items, pageSize, pageNumber, totalCount, totalPages);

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
                    JsonSerializer.Serialize(pageResult),
                    cacheOptions,
                    cancellationToken
                );
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Failed to save page result to Redis cache for key {CacheKey}", cacheKey);
            }
        }

        return pageResult;
    }
}
