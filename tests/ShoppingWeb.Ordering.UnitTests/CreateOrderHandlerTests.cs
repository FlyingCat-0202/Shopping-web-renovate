using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharedContracts;
using ShoppingWeb.Ordering.Application.Common.Interfaces;
using ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;
using ShoppingWeb.Ordering.Infrastructure;
using Xunit;

namespace ShoppingWeb.Ordering.UnitTests;

public class CreateOrderHandlerTests
{
    private static OrderDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<OrderDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new OrderDbContext(options);
    }

    [Fact]
    public async Task Handle_WhenCartIsEmpty_ReturnsValidationFailureAndDoesNotPublish()
    {
        await using var db = CreateInMemoryDb();
        var cartService = Substitute.For<ICartService>();
        var productService = Substitute.For<IProductService>();
        var cache = Substitute.For<IDistributedCache>();
        var publishEndpoint = Substitute.For<IPublishEndpoint>();

        var userId = Guid.NewGuid();
        cartService.GetCartByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new ExternalCartDto(Guid.NewGuid(), userId, [], 0m));

        var handler = new CreateOrderHandler(
            db, cartService, productService, cache,
            NullLogger<CreateOrderHandler>.Instance, publishEndpoint);

        var result = await handler.Handle(new CreateOrderCommand(userId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        Assert.Equal("Order.EmptyCart", result.Error.Code);
        Assert.Empty(db.Orders);
        await publishEndpoint.DidNotReceive()
            .Publish(Arg.Any<OrderCreatedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenProductInsufficientStock_ReturnsConflictFailure()
    {
        await using var db = CreateInMemoryDb();
        var cartService = Substitute.For<ICartService>();
        var productService = Substitute.For<IProductService>();
        var cache = Substitute.For<IDistributedCache>();
        var publishEndpoint = Substitute.For<IPublishEndpoint>();

        var userId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        cartService.GetCartByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new ExternalCartDto(Guid.NewGuid(), userId,
                [new ExternalCartItemDto(productId, "Keyboard", 100m, 5, 500m)], 500m));

        productService.GetProductByIdAsync(productId, Arg.Any<CancellationToken>())
            .Returns(new ExternalProductDto(productId, "Keyboard", 100m, InStock: 2, IsActive: true));

        var handler = new CreateOrderHandler(
            db, cartService, productService, cache,
            NullLogger<CreateOrderHandler>.Instance, publishEndpoint);

        var result = await handler.Handle(new CreateOrderCommand(userId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Conflict, result.Error!.Type);
        Assert.Equal("Order.InsufficientStock", result.Error.Code);
        Assert.Empty(db.Orders);
        await publishEndpoint.DidNotReceive()
            .Publish(Arg.Any<OrderCreatedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ValidCart_ComputesServerSideTotalAndPublishesOrderCreatedEvent()
    {
        await using var db = CreateInMemoryDb();
        var cartService = Substitute.For<ICartService>();
        var productService = Substitute.For<IProductService>();
        var cache = Substitute.For<IDistributedCache>();
        var publishEndpoint = Substitute.For<IPublishEndpoint>();

        var userId = Guid.NewGuid();
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();

        // Cart has stale/spoofed unit prices ($1), ProductService has authoritative prices ($50 and $10)
        cartService.GetCartByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new ExternalCartDto(Guid.NewGuid(), userId, [
                new ExternalCartItemDto(p1, "Mouse", 1m, 2, 2m),
                new ExternalCartItemDto(p2, "Pad", 1m, 3, 3m)
            ], 5m));

        productService.GetProductByIdAsync(p1, Arg.Any<CancellationToken>())
            .Returns(new ExternalProductDto(p1, "Mouse", 50m, InStock: 10, IsActive: true));
        productService.GetProductByIdAsync(p2, Arg.Any<CancellationToken>())
            .Returns(new ExternalProductDto(p2, "Pad", 10m, InStock: 10, IsActive: true));

        var handler = new CreateOrderHandler(
            db, cartService, productService, cache,
            NullLogger<CreateOrderHandler>.Instance, publishEndpoint);

        var result = await handler.Handle(new CreateOrderCommand(userId, PaymentMethod.CreditCard), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var savedOrder = await db.Orders.Include(o => o.OrderDetails).SingleAsync();
        Assert.Equal(result.Value, savedOrder.Id);
        Assert.Equal(130m, savedOrder.Total); // 2*50 + 3*10 = 130
        Assert.Equal(2, savedOrder.OrderDetails.Count);

        await publishEndpoint.Received(1).Publish(
            Arg.Is<OrderCreatedEvent>(e => e.OrderId == result.Value && e.UserId == userId && e.items.Count == 2),
            Arg.Any<CancellationToken>());
    }
}
