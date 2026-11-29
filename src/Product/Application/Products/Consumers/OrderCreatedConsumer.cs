using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using SharedContracts;
using ShoppingWeb.Product.Application.Products.Commands.DeductStock;

namespace ShoppingWeb.Product.Application.Products.Consumers;

public class OrderCreatedConsumer(
    ILogger<OrderCreatedConsumer> logger,
    ISender sender,
    IPublishEndpoint publishEndpoint
) : IConsumer<OrderCreatedEvent>
{
    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        try
        {
            var request = new DeductStockCommand(context.Message.items, context.Message.OrderId);

            var result = await sender.Send(request, context.CancellationToken);

            if (result)
            {
                await publishEndpoint.Publish(new StockReservationSuccessful(context.Message.OrderId), context.CancellationToken);
            }
            else
            {
                await publishEndpoint.Publish(new StockReservationFailed(context.Message.OrderId), context.CancellationToken);
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred when reserving stock for order: {OrderId}", context.Message.OrderId);
            throw;
        }
    }
}
