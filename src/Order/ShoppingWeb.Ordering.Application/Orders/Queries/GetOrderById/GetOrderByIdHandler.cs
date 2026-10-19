using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Ordering.Application.Common.DTOs;
using ShoppingWeb.Ordering.Application.Common.Models;
using ShoppingWeb.Ordering.Domain;
using ShoppingWeb.Ordering.Infrastructure;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShoppingWeb.Ordering.Application.Orders.Queries.GetOrderById;

public class GetOrderByIdHandler(
    OrderDbContext dbContext,
    Logger<GetOrderByIdHandler> logger,
    IDistributedCache cache
) : IRequestHandler<GetOrderByIdQuery, OrderDTO?>
{
    public async Task<OrderDTO?> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var cacheKey = $"orders:{request.Id}";

        try
        {
            byte[]? cacheData = await cache.GetAsync(cacheKey);
            if (cacheData is not null && cacheData.Length > 0)
            {
                var cacheResult = JsonSerializer.Deserialize<OrderDTO>(cacheData);
                if (cacheResult is not null)
                {
                    return cacheResult;
                }
            }
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to get order by id cache data, order id: {id}", request.Id);
            return null;
        }

        OrderDTO? order = null;
        try
        {
            order = await dbContext.Orders
                                   .AsNoTracking()
                                   .Where(p => p.Id == request.Id)
                                   .Select(p => new OrderDTO(
                                       p.Id,
                                       p.CreatedAt,
                                       p.Total,
                                       p.Status,
                                       p.OrderDetails.Select(od => new ProductInOrderDTO(
                                           od.ProductId,
                                           od.ProductName,
                                           od.UnitPrice,
                                           od.Quantity,
                                           od.UnitPrice * od.Quantity
                                       )).ToList()
                                   ))
                                   .FirstOrDefaultAsync(cancellationToken);

        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occured while getting order by id {id}", request.Id);
            return null;
        }

        try
        {
            var cacheOptions = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            };

            await cache.SetStringAsync(
                    cacheKey,
                    JsonSerializer.Serialize(order),
                    cacheOptions,
                    cancellationToken
            );
        }
        catch (Exception e)
        {
            logger.LogWarning(e, $"Failed to create new order id cache to redis, id: {request.Id}");
            return null;
        }

        return order;
    }
}
