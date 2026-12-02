using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using SharedContracts;
using ShoppingWeb.Cart.Application.Carts.Commands.ClearCart;
using ShoppingWeb.Cart.Application.Carts.Commands.RemovePurchasedItems;

namespace ShoppingWeb.Cart.Application.Carts.Consumers;

public class OrderCompletedConsumer(
    ILogger<OrderCompletedConsumer> logger,
    ISender sender
) : IConsumer<OrderCompletedEvent>
{
    public async Task Consume(ConsumeContext<OrderCompletedEvent> context)
    {
        var userId = context.Message.UserId;

        try
        {
            if (context.Message.PurchasedProductIds is { Count: > 0 } purchasedIds)
            {
                var removed = await sender.Send(new RemovePurchasedItemsCommand(userId, purchasedIds), context.CancellationToken);
                if (!removed)
                {
                    throw new InvalidOperationException($"Failed to remove purchased items from cart for user {userId} on order {context.Message.OrderId}.");
                }
                logger.LogInformation("Removed {Count} purchased items from cart for user {UserId} after order {OrderId} completed",
                    purchasedIds.Count, userId, context.Message.OrderId);
            }
            else
            {
                var cleared = await sender.Send(new ClearCartCommand(userId), context.CancellationToken);
                if (!cleared)
                {
                    throw new InvalidOperationException($"Failed to clear cart for user {userId} on order {context.Message.OrderId}.");
                }
                logger.LogInformation("Cleared cart for user {UserId} after order {OrderId} completed", userId, context.Message.OrderId);
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "Unable to update cart for user {UserId}", userId);
            throw;
        }
    }
}
