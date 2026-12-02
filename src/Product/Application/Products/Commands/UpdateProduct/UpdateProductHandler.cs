using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Product.Application.Common;
using ShoppingWeb.Products.Infrastructure;

namespace Application.Products.Commands.UpdateProduct;

public class UpdateProductHandler(
        ProductDbContext dbContext,
        IDistributedCache cache,
        ILogger<UpdateProductHandler> logger
    ) : IRequestHandler<UpdateProductCommand, bool>
{
    public async Task<bool> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var product = await dbContext.Products.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

            if (product is null)
            {
                return false;
            }

            product.UpdateDetails(
                request.Name,
                request.ImgUrl,
                request.Description,
                request.Price,
                request.InStock,
                request.CategoryId);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occured while updating product {ProductId}", request.Id);
            return false;
        }

        try
        {
            await cache.RemoveAsync(ProductCacheKeys.ByIdKey(request.Id), cancellationToken);
            await ProductCacheKeys.InvalidatePagesAsync(cache, cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to clear Redis cache while updating product {ProductId}", request.Id);
        }

        return true;
    }
}
