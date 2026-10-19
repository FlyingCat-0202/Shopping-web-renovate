using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Ordering.Application.Common.DTOs;
using ShoppingWeb.Ordering.Application.Common.Models;
using ShoppingWeb.Ordering.Infrastructure;
using StackExchange.Redis;
using System.Net.Http.Headers;
using System.Numerics;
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
        var pageSize = request.PageSize;
        var cacheKey = $"orders:page:{pageNumber}:size:{pageSize}";

        try
        {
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
            logger.LogError(e, $"Failed to get cache order page {pageNumber} and size {pageSize}");
            return new PageResult<OrderDTO>([], pageSize, pageNumber, 0, 0);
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
            logger.LogError(e, "An error occured while getting order");
            return new PageResult<OrderDTO>([], pageSize, pageNumber, 0, 0);
        }

        var totalPages = (int)((totalCount + 1) / pageSize);
        var pageResult = new PageResult<OrderDTO>([], pageSize, pageNumber, totalCount, totalPages);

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
            logger.LogWarning(e, "Failed to save page result to Redis cache for key {cacheKey}", cacheKey);
        }

        return pageResult;
    }
}
