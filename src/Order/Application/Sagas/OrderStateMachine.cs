using MassTransit;
using SharedContracts;
using ShoppingWeb.Ordering.Domain;

namespace ShoppingWeb.Ordering.Application.Sagas;

public class OrderStateMachine : MassTransitStateMachine<OrderState>
{
    public State Submitted { get; private set; } = null!;
    public State AwaitingPayment { get; private set; } = null!;
    public State Completed { get; private set; } = null!;
    public State Cancelled { get; private set; } = null!;

    public Event<OrderCreatedEvent> OrderCreated { get; private set; } = null!;
    public Event<StockReservationSuccessful> StockReserveSuccess { get; private set; } = null!;
    public Event<StockReservationFailed> StockReserveFail { get; private set; } = null!;
    public Event<PaymentSuccessful> PaymentSuccess { get; private set; } = null!;
    public Event<PaymentFailed> PaymentFail { get; private set; } = null!;

    public Schedule<OrderState, OrderPaymentTimeout> PaymentTimeout { get; private set; } = null!;

    public OrderStateMachine()
    {
        InstanceState(x => x.CurrentState);
        SetCompletedWhenFinalized();

        Event(() => OrderCreated, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => StockReserveSuccess, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => StockReserveFail, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => PaymentSuccess, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => PaymentFail, x => x.CorrelateById(m => m.Message.OrderId));

        Schedule(() => PaymentTimeout, instance => instance.PaymentTimeoutTokenId, s =>
        {
            s.Delay = TimeSpan.FromMinutes(15);
            s.Received = r => r.CorrelateById(m => m.Message.OrderId);
        });

        Initially(
            When(OrderCreated)
                .Then(context =>
                {
                    context.Saga.UserId = context.Message.UserId;
                    context.Saga.CreatedAt = context.Message.CreatedAt;
                    context.Saga.Updated = DateTime.UtcNow;
                    context.Saga.Paid = false;
                    context.Saga.PaymentMethod = context.Message.PaymentMethod;
                    context.Saga.Items = context.Message.items;
                })
                .TransitionTo(Submitted)
        );

        During(Submitted,
            When(StockReserveSuccess)
                .Then(context =>
                {
                    context.Saga.Updated = DateTime.UtcNow;
                })
                .IfElse(
                    context => context.Saga.PaymentMethod == PaymentMethod.CreditCard,

                    cardBranch => cardBranch
                        .Publish(context => new ProcessCardPayment(context.Saga.CorrelationId))
                        .Schedule(PaymentTimeout, context => new OrderPaymentTimeout(context.Saga.CorrelationId))
                        .TransitionTo(AwaitingPayment),

                    codBranch => codBranch
                        .Publish(context => new OrderCompletedEvent(
                            context.Saga.CorrelationId,
                            context.Saga.UserId,
                            IsPaid: false,
                            PurchasedProductIds: context.Saga.Items.Select(i => i.ProductId).ToList()))
                        .TransitionTo(Completed)
                        .Finalize()
                ),
            When(StockReserveFail)
                .Then(context =>
                {
                    context.Saga.Updated = DateTime.UtcNow;
                })
                .Publish(context => new OrderCancelledEvent(context.Saga.CorrelationId, "Stock reservation failed"))
                .TransitionTo(Cancelled)
                .Finalize()
        );

        During(AwaitingPayment,
            When(PaymentSuccess)
                .Unschedule(PaymentTimeout)
                .Then(context =>
                {
                    context.Saga.Updated = DateTime.UtcNow;
                    context.Saga.Paid = true;
                })
                .Publish(context => new OrderCompletedEvent(
                    context.Saga.CorrelationId,
                    context.Saga.UserId,
                    IsPaid: true,
                    PurchasedProductIds: context.Saga.Items.Select(i => i.ProductId).ToList()))
                .TransitionTo(Completed)
                .Finalize(),

            When(PaymentFail)
                .Unschedule(PaymentTimeout)
                .Then(context =>
                {
                    context.Saga.Updated = DateTime.UtcNow;
                })
                .Publish(context => new RestoreStockCommand(context.Saga.CorrelationId, context.Saga.Items))
                .Publish(context => new OrderCancelledEvent(context.Saga.CorrelationId, "Payment failed"))
                .TransitionTo(Cancelled)
                .Finalize(),

            When(PaymentTimeout.Received)
                .Then(context =>
                {
                    context.Saga.Updated = DateTime.UtcNow;
                })
                .Publish(context => new RestoreStockCommand(context.Saga.CorrelationId, context.Saga.Items))
                .Publish(context => new OrderCancelledEvent(context.Saga.CorrelationId, "Payment timed out"))
                .TransitionTo(Cancelled)
                .Finalize()
        );
    }
}
