using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using SharedContracts;
using ShoppingWeb.Product.Application.Common;
using ShoppingWeb.Products.Infrastructure;

namespace ShoppingWeb.Product.Application.Products.Consumers;

public class RestoreStockConsumer(
    ProductDbContext dbContext,
    IDistributedCache cache,
    ILogger<RestoreStockConsumer> logger
) : IConsumer<RestoreStockCommand>
{
    public async Task Consume(ConsumeContext<RestoreStockCommand> context)
    {
        var items = context.Message.Items;
        if (items == null || items.Count == 0) return;

        var groupedItems = items
            .Where(i => i.Quantity > 0)
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .OrderBy(i => i.ProductId)
            .ToList();

        if (groupedItems.Count == 0) return;

        try
        {
            var valueList = string.Join(", ", groupedItems.Select(i => $"('{i.ProductId}'::uuid, {i.Quantity})"));

            var sql = $"""
            WITH return_items (product_id, qty) AS (
                VALUES {valueList}
            )
            UPDATE "Products" p
            SET "InStock" = p."InStock" + ri.qty
            FROM return_items ri
            WHERE p."Id" = ri.product_id;
            """;

            await dbContext.Database.ExecuteSqlRawAsync(sql, context.CancellationToken);
            logger.LogInformation("Successfully restored stock for cancelled order {OrderId}", context.Message.OrderId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to restore stock for cancelled order {OrderId}", context.Message.OrderId);
            throw;
        }

        try
        {
            foreach (var item in groupedItems)
            {
                await cache.RemoveAsync(ProductCacheKeys.ByIdKey(item.ProductId), context.CancellationToken);
            }
            await ProductCacheKeys.InvalidatePagesAsync(cache, context.CancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to invalidate Redis product cache after restoring stock for cancelled order {OrderId}", context.Message.OrderId);
        }
    }
}
