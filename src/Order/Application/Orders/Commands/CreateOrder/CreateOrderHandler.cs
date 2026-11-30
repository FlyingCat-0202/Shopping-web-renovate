using MassTransit;
using MediatR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using SharedContracts;
using ShoppingWeb.Ordering.Application.Common.Interfaces;
using ShoppingWeb.Ordering.Domain;
using ShoppingWeb.Ordering.Infrastructure;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;

public class CreateOrderHandler(
    OrderDbContext dbContext,
    ICartService cartService,
    IProductService productService,
    IDistributedCache cache,
    ILogger<CreateOrderHandler> logger,
    IPublishEndpoint publishEndpoint
) : IRequestHandler<CreateOrderCommand, Guid?>
{
    public async Task<Guid?> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty)
        {
            logger.LogWarning("Cannot create order for empty UserId.");
            return null;
        }

        try
        {
            // 1. Fetch authoritative cart items from Cart Service (ignore any client-sent prices/totals)
            var cart = await cartService.GetCartByUserIdAsync(request.UserId, cancellationToken);
            if (cart is null || cart.Items.Count == 0)
            {
                logger.LogWarning("Cannot create order: cart is empty or not found for user {UserId}.", request.UserId);
                return null;
            }

            // Filter to selected items when SelectedProductIds is specified; otherwise checkout entire cart
            var itemsToCheckout = cart.Items;
            if (request.SelectedProductIds is not null)
            {
                var selectedSet = request.SelectedProductIds.Where(id => id != Guid.Empty).ToHashSet();
                if (selectedSet.Count == 0)
                {
                    logger.LogWarning("Cannot create order: no valid products were selected for user {UserId}.", request.UserId);
                    return null;
                }

                itemsToCheckout = cart.Items.Where(i => selectedSet.Contains(i.ProductId)).ToList();
                if (itemsToCheckout.Count != selectedSet.Count)
                {
                    logger.LogWarning("Some selected products were not found in cart for user {UserId}.", request.UserId);
                    return null;
                }
            }

            // 2. Fetch authoritative product details & prices from Product Service
            var productTasks = itemsToCheckout
                .Select(item => productService.GetProductByIdAsync(item.ProductId, cancellationToken))
                .ToList();

            var products = await Task.WhenAll(productTasks);

            var verifiedItems = new List<(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity)>();

            for (int i = 0; i < itemsToCheckout.Count; i++)
            {
                var cartItem = itemsToCheckout[i];
                var product = products[i];

                if (product is null || !product.IsActive)
                {
                    logger.LogWarning("Product {ProductId} is missing or inactive during checkout for user {UserId}.", cartItem.ProductId, request.UserId);
                    return null;
                }

                if (cartItem.Quantity <= 0 || product.InStock < cartItem.Quantity)
                {
                    logger.LogWarning("Insufficient stock for product {ProductId} (requested {Requested}, in stock {InStock}).", product.Id, cartItem.Quantity, product.InStock);
                    return null;
                }

                verifiedItems.Add((product.Id, product.Name, product.Price, cartItem.Quantity));
            }

            // 3. Calculate authoritative Total server-side
            var total = verifiedItems.Sum(x => x.UnitPrice * x.Quantity);

            // 4. Create Order and persist OrderDetails
            Order od = Order.Create(request.UserId, total);
            foreach (var item in verifiedItems)
            {
                od.AddDetail(item.ProductId, item.ProductName, item.Quantity, item.UnitPrice);
            }

            dbContext.Add(od);

            // 5. Publish OrderCreatedEvent into Transactional Outbox to start Saga
            var sagaItems = verifiedItems
                .Select(x => new OrderItemDTO(x.ProductId, x.Quantity))
                .ToList();

            await publishEndpoint.Publish(new OrderCreatedEvent(
                od.Id,
                request.UserId,
                od.CreatedAt,
                sagaItems,
                request.PaymentMethod
            ), cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                await cache.RemoveAsync("orders:all", cancellationToken);
                await cache.RemoveAsync($"orders:user:{request.UserId}", cancellationToken);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Failed to clear Redis cache for orders after creation.");
            }

            return od.Id;
        }
        catch (Exception e)
        {
            logger.LogError(e, "An error occurred while creating order for user {UserId}", request.UserId);
            return null;
        }
    }
}
