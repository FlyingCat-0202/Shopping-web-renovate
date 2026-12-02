using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using SharedContracts;
using ShoppingWeb.Ordering.Application.Common;
using ShoppingWeb.Ordering.Domain;
using ShoppingWeb.Ordering.Infrastructure;

namespace ShoppingWeb.Ordering.Application.Orders.Consumers;

public class OrderCompletedConsumer(
    OrderDbContext dbContext,
    IDistributedCache cache,
    ILogger<OrderCompletedConsumer> logger
) : IConsumer<OrderCompletedEvent>
{
    public async Task Consume(ConsumeContext<OrderCompletedEvent> context)
    {
        var order = await dbContext.Orders
            .FirstOrDefaultAsync(o => o.Id == context.Message.OrderId, context.CancellationToken);

        if (order is null)
        {
            logger.LogWarning("Order {OrderId} not found when handling OrderCompletedEvent.", context.Message.OrderId);
            return;
        }

        if (context.Message.IsPaid)
        {
            order.Paid();
        }

        order.ChangeStatus(OrderStatus.Processing);
        await dbContext.SaveChangesAsync(context.CancellationToken);

        try
        {
            await OrderCache.InvalidateAsync(cache, order.Id, order.UserId, context.CancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to invalidate cache for completed order {OrderId}", order.Id);
        }

        logger.LogInformation("Order {OrderId} marked as Processing (IsPaid={IsPaid}).", order.Id, context.Message.IsPaid);
    }
}
