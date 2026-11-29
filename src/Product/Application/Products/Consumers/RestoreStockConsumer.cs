using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedContracts;
using ShoppingWeb.Products.Infrastructure;

namespace ShoppingWeb.Product.Application.Products.Consumers;

public class RestoreStockConsumer(
    ProductDbContext dbContext,
    ILogger<RestoreStockConsumer> logger
) : IConsumer<RestoreStockCommand>
{
    public async Task Consume(ConsumeContext<RestoreStockCommand> context)
    {
        var items = context.Message.Items;
        if (items == null || items.Count == 0) return;

        try
        {
            var valueList = string.Join(", ", items.OrderBy(i => i.ProductId)
                                                   .Select(i => $"('{i.ProductId}'::uuid, {i.Quantity})"));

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
    }
}
