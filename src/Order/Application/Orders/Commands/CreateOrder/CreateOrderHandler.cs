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
) : IRequestHandler<CreateOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result<Guid>.Failure(new Error(
                "Order.InvalidUser",
                "User ID is required.",
                ErrorType.Validation));
        }

        // 1. Fetch authoritative cart items from Cart Service (ignore any client-sent prices/totals)
        var cart = await cartService.GetCartByUserIdAsync(request.UserId, cancellationToken);
        if (cart is null || cart.Items.Count == 0)
        {
            return Result<Guid>.Failure(new Error(
                "Order.EmptyCart",
                "Your cart is empty.",
                ErrorType.Validation));
        }

        // Filter to selected items when SelectedProductIds is specified; otherwise checkout entire cart
        var itemsToCheckout = cart.Items;
        if (request.SelectedProductIds is not null)
        {
            var selectedSet = request.SelectedProductIds.Where(id => id != Guid.Empty).ToHashSet();
            if (selectedSet.Count == 0)
            {
                return Result<Guid>.Failure(new Error(
                    "Order.EmptySelection",
                    "No valid products were selected.",
                    ErrorType.Validation));
            }

            itemsToCheckout = cart.Items.Where(i => selectedSet.Contains(i.ProductId)).ToList();
            if (itemsToCheckout.Count != selectedSet.Count)
            {
                return Result<Guid>.Failure(new Error(
                    "Order.CartItemNotFound",
                    "Some selected products were not found in your cart.",
                    ErrorType.NotFound));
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
                return Result<Guid>.Failure(new Error(
                    "Order.ProductUnavailable",
                    $"Product '{cartItem.ProductId}' is no longer available.",
                    ErrorType.NotFound));
            }

            if (cartItem.Quantity <= 0 || product.InStock < cartItem.Quantity)
            {
                return Result<Guid>.Failure(new Error(
                    "Order.InsufficientStock",
                    $"Only {product.InStock} units of '{product.Name}' left in stock.",
                    ErrorType.Conflict));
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

        return Result<Guid>.Success(od.Id);
    }
}
