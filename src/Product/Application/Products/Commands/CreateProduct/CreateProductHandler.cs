namespace Application.Products.Commands.CreateProduct;

using MediatR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Product.Application.Common;
using ShoppingWeb.Products.Domain;
using ShoppingWeb.Products.Infrastructure;

public class CreateProductHandler(
    ProductDbContext dbContext,
    IDistributedCache cache,
    ILogger<CreateProductHandler> logger)
    : IRequestHandler<CreateProductCommand, bool>
{
    public async Task<bool> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var product = Product.CreateProduct(
                request.Name,
                request.ImgUrl,
                request.Description,
                request.Price,
                request.InStock,
                request.CategoryId
            );

            dbContext.Products.Add(product);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while creating the product");
            return false; 
        }

        try
        {
            await ProductCacheKeys.InvalidatePagesAsync(cache, cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Failed to invalidate Redis product page cache");
        }

        return true;
    }
}
