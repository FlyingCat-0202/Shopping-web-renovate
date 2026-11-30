using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Ordering.Infrastructure;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.DeleteOrderDetail;

public class DeleteOrderDetaiHandler(
    OrderDbContext dbContext,
    ILogger<DeleteOrderDetaiHandler> logger,
    IDistributedCache cache
) : IRequestHandler<DeleteOrderDetailCommand, bool>
{
    public async Task<bool> Handle(DeleteOrderDetailCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var od = await dbContext.OrderDetails.FirstOrDefaultAsync(od => od.OrderId == request.OrderId && od.ProductId == request.ProductId, cancellationToken);
            if (od is null)
            {
                return false;
            }

            od.DeleteOrderDetail();
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, $"An error occured while deleting order detail, order id: {request.OrderId}, product id: {request.ProductId}");
            return false;
        }

        try
        {
            await cache.RemoveAsync($"orders:order:{request.OrderId}", cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to remove cache order detail, order id: {orderId}", request.OrderId);
        }

        return true;
    }
}
