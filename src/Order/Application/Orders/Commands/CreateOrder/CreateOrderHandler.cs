using MediatR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Ordering.Domain;
using ShoppingWeb.Ordering.Infrastructure;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;

public class CreateOrderHandler(
    OrderDbContext dbContext,
    IDistributedCache cache,
    ILogger<CreateOrderHandler> logger
) : IRequestHandler<CreateOrderCommand, bool>
{
    public async Task<bool> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = request.UserId == default ? Guid.NewGuid() : request.UserId;
            Order od = Order.Create(userId, request.Total);

            dbContext.Add(od);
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

            return true;
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while creating order for user {UserId}", request.UserId);
            return false;
        }
    }
}
