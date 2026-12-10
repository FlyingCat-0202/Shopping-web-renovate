using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using SharedContracts;
using ShoppingWeb.Ordering.Application.Sagas;
using ShoppingWeb.Ordering.Domain;
using Xunit;

namespace ShoppingWeb.Ordering.UnitTests;

public class OrderStateMachineTests
{
    private static async Task<ServiceProvider> CreateHarnessAsync()
    {
        var provider = new ServiceCollection()
            .AddMassTransitTestHarness(x =>
            {
                x.SetTestTimeouts(testInactivityTimeout: TimeSpan.FromSeconds(2), testTimeout: TimeSpan.FromSeconds(5));
                x.AddDelayedMessageScheduler();
                x.AddSagaStateMachine<OrderStateMachine, OrderState>();
                x.UsingInMemory((context, cfg) =>
                {
                    cfg.UseDelayedMessageScheduler();
                    cfg.ConfigureEndpoints(context);
                });
            })
            .BuildServiceProvider(true);

        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        return provider;
    }

    [Fact]
    public async Task CreditCardOrder_HappyPath_CompletesWithIsPaidTrue()
    {
        await using var provider = await CreateHarnessAsync();
        var harness = provider.GetRequiredService<ITestHarness>();
        var sagaHarness = harness.GetSagaStateMachineHarness<OrderStateMachine, OrderState>();

        var orderId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        await harness.Bus.Publish(new OrderCreatedEvent(
            orderId, userId, DateTime.UtcNow, [new OrderItemDTO(productId, 2)], PaymentMethod.CreditCard));

        Assert.True(await sagaHarness.Created.Any(x => x.CorrelationId == orderId));
        Assert.NotNull(await sagaHarness.Exists(orderId, x => x.Submitted));

        await harness.Bus.Publish(new StockReservationSuccessful(orderId));
        Assert.NotNull(await sagaHarness.Exists(orderId, x => x.AwaitingPayment));
        Assert.True(await harness.Published.Any<ProcessCardPayment>(x => x.Context.Message!.OrderId == orderId));

        await harness.Bus.Publish(new PaymentSuccessful(orderId));
        Assert.True(await harness.Published.Any<OrderCompletedEvent>(x =>
            x.Context.Message!.OrderId == orderId &&
            x.Context.Message!.UserId == userId &&
            x.Context.Message!.IsPaid));
    }

    [Fact]
    public async Task CodOrder_WhenStockReserved_CompletesWithoutCardPayment()
    {
        await using var provider = await CreateHarnessAsync();
        var harness = provider.GetRequiredService<ITestHarness>();
        var sagaHarness = harness.GetSagaStateMachineHarness<OrderStateMachine, OrderState>();

        var orderId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        await harness.Bus.Publish(new OrderCreatedEvent(
            orderId, userId, DateTime.UtcNow, [new OrderItemDTO(productId, 1)], PaymentMethod.COD));

        Assert.True(await sagaHarness.Created.Any(x => x.CorrelationId == orderId));
        Assert.NotNull(await sagaHarness.Exists(orderId, x => x.Submitted));

        await harness.Bus.Publish(new StockReservationSuccessful(orderId));

        Assert.True(await harness.Published.Any<OrderCompletedEvent>(x =>
            x.Context.Message!.OrderId == orderId &&
            !x.Context.Message!.IsPaid));
        Assert.False(await harness.Published.Any<ProcessCardPayment>(x => x.Context.Message!.OrderId == orderId));
    }

    [Fact]
    public async Task CreditCardOrder_WhenPaymentTimesOut_RestoresStockAndCancelsOrder()
    {
        await using var provider = await CreateHarnessAsync();
        var harness = provider.GetRequiredService<ITestHarness>();
        var sagaHarness = harness.GetSagaStateMachineHarness<OrderStateMachine, OrderState>();

        var orderId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        await harness.Bus.Publish(new OrderCreatedEvent(
            orderId, userId, DateTime.UtcNow, [new OrderItemDTO(productId, 2)], PaymentMethod.CreditCard));

        Assert.True(await sagaHarness.Created.Any(x => x.CorrelationId == orderId));
        Assert.NotNull(await sagaHarness.Exists(orderId, x => x.Submitted));

        await harness.Bus.Publish(new StockReservationSuccessful(orderId));
        Assert.NotNull(await sagaHarness.Exists(orderId, x => x.AwaitingPayment));

        await harness.Bus.Publish(new OrderPaymentTimeout(orderId));

        Assert.True(await harness.Published.Any<RestoreStockCommand>(x => x.Context.Message!.OrderId == orderId));
        Assert.True(await harness.Published.Any<OrderCancelledEvent>(x =>
            x.Context.Message!.OrderId == orderId &&
            x.Context.Message!.Reason == "Payment timed out"));
    }
}
