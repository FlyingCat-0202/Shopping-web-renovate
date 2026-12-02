using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Ordering.Application.Common;
using ShoppingWeb.Ordering.Infrastructure;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.DeleteOrder;

public class DeleteOrderHandler(
    OrderDbContext dbContext,
    ILogger<DeleteOrderHandler> logger,
    IDistributedCache cache
) : IRequestHandler<DeleteOrderCommand, bool>
{
    public async Task<bool> Handle(DeleteOrderCommand request, CancellationToken cancellationToken)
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
            order.ChangeStatus(Domain.OrderStatus.Deleted);

            var od = await dbContext.OrderDetails.Where(od => od.OrderId == request.Id)
                                                 .ToListAsync(cancellationToken);

            foreach(var orderDetail in od)
            {
                orderDetail.DeleteOrderDetail();
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occured while deleting order {id}", request.Id);
            return false;
        }

        try
        {
            await OrderCache.InvalidateAsync(cache, request.Id, userId, cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, $"Failed to remove cache from redis for {request.Id} or all");
        }

        return true;
    }
}
