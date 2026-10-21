using MediatR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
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
        try
        {
            foreach (var product in request.Products)
            {
                var productId = product.ProductId != Guid.Empty ? product.ProductId : product.Id;
                var productName = !string.IsNullOrWhiteSpace(product.ProductName) ? product.ProductName : product.Name;

                OrderDetail od = OrderDetail.CreateOrderDetail(
                    request.Id,
                    productId,
                    productName,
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
            await cache.RemoveAsync($"orders:order:{request.Id}", cancellationToken);
            await cache.RemoveAsync($"orders:{request.Id}", cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to invalidate cache for order ID: {OrderId}", request.Id);
        }

        return true;
    }
}
