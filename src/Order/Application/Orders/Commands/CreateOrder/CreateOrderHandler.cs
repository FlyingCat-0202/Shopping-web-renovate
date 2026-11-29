using MassTransit;
using MediatR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using SharedContracts;
using ShoppingWeb.Ordering.Domain;
using ShoppingWeb.Ordering.Infrastructure;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;

public class CreateOrderHandler(
    OrderDbContext dbContext,
    IDistributedCache cache,
    ILogger<CreateOrderHandler> logger,
    IPublishEndpoint publishEndpoint
) : IRequestHandler<CreateOrderCommand, Guid?>
{
    public async Task<Guid?> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = request.UserId == default ? Guid.NewGuid() : request.UserId;
            Order od = Order.Create(userId, request.Total);

            dbContext.Add(od);

            

            await publishEndpoint.Publish(new OrderCreatedEvent(
                od.Id,
                userId,
                od.CreatedAt,
                request.items,
                request.PaymentMethod
            ), cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                await cache.RemoveAsync("orders:all", cancellationToken);
                await cache.RemoveAsync($"orders:user:{userId}", cancellationToken);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Failed to clear Redis cache for orders after creation.");
            }

            return od.Id;
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while creating order for user {UserId}", request.UserId);
            return null;
        }
    }
}
