using MediatR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Ordering.Domain;
using ShoppingWeb.Ordering.Infrastructure;
using System.Net.Http.Headers;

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
                OrderDetail od = OrderDetail.CreateOrderDetail(request.Id, product.Id, product.Name, product.Quantity, product.UnitPrice);
                dbContext.OrderDetails.Add(od);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, $"An error occured while adding order detail, order id: {request.Id}");
            return false;
        }

        try
        {
            await cache.RemoveAsync($"orders:order:{request.Id}");
        }
        catch (Exception e)
        {
            logger.LogWarning(e, $"Failed to cache order detail to redis with order id {request.Id}");
        }

        return true;
    }
}
