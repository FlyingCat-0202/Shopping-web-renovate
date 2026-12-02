using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Product.Application.Common;
using ShoppingWeb.Products.Infrastructure;

namespace Application.Products.Commands.DeleteProduct;

public class DeleteProductHandler(ProductDbContext dbContext, IDistributedCache cache, ILogger<DeleteProductHandler> logger)
        : IRequestHandler<DeleteProductCommand, bool>
{
    public async Task<bool> Handle(DeleteProductCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var product = await dbContext.Products.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

            if (product is null)
            {
                return false;
            }

            product.DeleteProduct();
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occured while deleting product {ProductId}", request.Id);
            return false;
        }

        try
        {
            await cache.RemoveAsync(ProductCacheKeys.ByIdKey(request.Id), cancellationToken);
            await ProductCacheKeys.InvalidatePagesAsync(cache, cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to clear Redis cache while deleting product {ProductId}", request.Id);
        }

        return true;
    }
}
