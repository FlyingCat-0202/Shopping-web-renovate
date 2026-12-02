using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Product.Application.Common;
using ShoppingWeb.Products.Infrastructure;

namespace ShoppingWeb.Product.Application.Products.Commands.DeductStock;

public class DeductStockHandler(
    ProductDbContext dbContext,
    IDistributedCache cache,
    ILogger<DeductStockHandler> logger
) : IRequestHandler<DeductStockCommand, bool>
{
    public async Task<bool> Handle(DeductStockCommand request, CancellationToken cancellationToken)
    {
        if (request.items is null || request.items.Count == 0 || request.items.Any(i => i.Quantity <= 0))
        {
            return false;
        }

        var groupedItems = request.items
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .OrderBy(i => i.ProductId)
            .ToList();

        List<Guid> updatedProductIds;
        try
        {
            var valueList = string.Join(", ", groupedItems.Select(i => $"('{i.ProductId}'::uuid, {i.Quantity})"));

            var sql = $"""
            WITH order_items (product_id, qty) AS (
                VALUES {valueList}
            ),
            eligible AS (
                SELECT p."Id", oi.qty
                FROM "Products" p
                JOIN order_items oi ON p."Id" = oi.product_id
                WHERE p."InStock" >= oi.qty
                  AND p."IsActive" = true
                ORDER BY p."Id"
                FOR UPDATE
            )
            UPDATE "Products" p
            SET "InStock" = p."InStock" - e.qty
            FROM eligible e
            WHERE p."Id" = e."Id"
              AND p."InStock" >= e.qty
              AND (SELECT COUNT(*) FROM eligible) = {groupedItems.Count}
            RETURNING p."Id";
            """;

            updatedProductIds = await dbContext.Database
                                               .SqlQueryRaw<Guid>(sql)
                                               .ToListAsync(cancellationToken);

            if (updatedProductIds.Count != groupedItems.Count)
            {
                return false;
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while deducting stock for order {OrderId}", request.OrderId);
            throw;
        }

        try
        {
            foreach (var productId in updatedProductIds)
            {
                await cache.RemoveAsync(ProductCacheKeys.ByIdKey(productId), cancellationToken);
            }
            await ProductCacheKeys.InvalidatePagesAsync(cache, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to invalidate Redis product cache after deducting stock for order {OrderId}", request.OrderId);
        }

        return true;
    }
}
