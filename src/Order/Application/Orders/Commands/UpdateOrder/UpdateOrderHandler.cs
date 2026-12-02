using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Ordering.Application.Common;
using ShoppingWeb.Ordering.Infrastructure;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.UpdateOrder;

public class UpdateOrderHandler(
    OrderDbContext dbContext,
    ILogger<UpdateOrderHandler> logger,
    IDistributedCache cache
) : IRequestHandler<UpdateOrderCommand, bool>
{
    public async Task<bool> Handle(UpdateOrderCommand request, CancellationToken cancellationToken)
    {
        Guid userId;
        try
        {
            var order = await dbContext.Orders.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

            if (order is null)
            {
                return false;
            }

            userId = order.UserId;
            order.Update(request.CreatedAt, request.Total, request.Status);
            if (request.IsPaid)
            {
                order.Paid();
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, $"An error occured while updating order {request.Id}");
            return false;
        }

        try
        {
            await OrderCache.InvalidateAsync(cache, request.Id, userId, cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to cache while removing orders");
        }

        return true;
    }
}
