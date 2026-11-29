using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using SharedContracts;
using ShoppingWeb.Cart.Application.Carts.Commands.ClearCart;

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
            await sender.Send(new ClearCartCommand(userId));
            logger.LogInformation("Successfully cleared cart for user {UserId} after order {OrderId} completed", userId, context.Message.OrderId);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Unable to clear cart for user {UserId}", userId);
            throw;
        }
    }
}
