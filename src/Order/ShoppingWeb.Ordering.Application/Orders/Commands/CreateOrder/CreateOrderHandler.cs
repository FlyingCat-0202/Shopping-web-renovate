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
            Order od = Order.Create();

            dbContext.Add(od);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occured while creating order");
            return false;
        }

        try
        {
            await cache.RemoveAsync("orders:all", cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to clear Redis cache for orders:all");
        }

        return true;
    }
}
