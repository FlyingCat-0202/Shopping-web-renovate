using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Ordering.Application.Common;
using ShoppingWeb.Ordering.Domain;
using ShoppingWeb.Ordering.Infrastructure;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.AddOrderDetail;

public class AddOrderDetailHandler(
    OrderDbContext dbContext,
    ILogger<AddOrderDetailHandler> logger,
    IDistributedCache cache
) : IRequestHandler<AddOrderDetailCommand, bool>
{
    public async Task<bool> Handle(AddOrderDetailCommand request, CancellationToken cancellationToken)
    {
        Guid? userId;
        try
        {
            userId = await dbContext.Orders
                .Where(o => o.Id == request.Id)
                .Select(o => (Guid?)o.UserId)
                .FirstOrDefaultAsync(cancellationToken);

            if (userId is null)
            {
                return false;
            }

            foreach (var product in request.Products)
            {
                OrderDetail od = OrderDetail.CreateOrderDetail(
                    request.Id,
                    product.ProductId,
                    product.ProductName,
                    product.Quantity,
                    product.UnitPrice
                );

                dbContext.OrderDetails.Add(od);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while adding order details to order ID: {OrderId}", request.Id);
            return false;
        }

        try
        {
            await OrderCache.InvalidateAsync(cache, request.Id, userId, cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to invalidate cache for order ID: {OrderId}", request.Id);
        }

        return true;
    }
}
