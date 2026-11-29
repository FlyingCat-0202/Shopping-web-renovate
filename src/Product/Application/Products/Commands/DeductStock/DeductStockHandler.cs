using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Products.Infrastructure;

namespace ShoppingWeb.Product.Application.Products.Commands.DeductStock;

public class DeductStockHandler(
    ProductDbContext dbContext,
    ILogger<DeductStockHandler> logger
) : IRequestHandler<DeductStockCommand, bool>
{
    public async Task<bool> Handle(DeductStockCommand request, CancellationToken cancellationToken)
    {
        if (request.items is null || request.items.Count == 0)
        {
            return false;
        }

        var groupedItems = request.items
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .OrderBy(i => i.ProductId)
            .ToList();

        if (groupedItems.Any(i => i.Quantity <= 0))
        {
            return false;
        }

        try
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            var valueList = string.Join(", ", groupedItems.Select(i => $"('{i.ProductId}'::uuid, {i.Quantity})"));

            var sql = $"""
            WITH order_items (product_id, qty) AS (
                VALUES {valueList}
            )
            UPDATE "Products" p
            SET "InStock" = p."InStock" - oi.qty
            FROM order_items oi
            WHERE p."Id" = oi.product_id 
              AND p."InStock" >= oi.qty
              AND p."IsActive" = true
            RETURNING p."Id";
            """;

            var updatedProductIds = await dbContext.Database
                                                   .SqlQueryRaw<Guid>(sql)
                                                   .ToListAsync(cancellationToken);

            if (updatedProductIds.Count != groupedItems.Count)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while deducting stock for order {OrderId}", request.OrderId);
            return false;
        }

        return true;
    }
}
