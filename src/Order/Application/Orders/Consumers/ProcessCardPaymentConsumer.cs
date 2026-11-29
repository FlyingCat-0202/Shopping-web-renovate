using MassTransit;
using Microsoft.Extensions.Logging;
using SharedContracts;

namespace ShoppingWeb.Ordering.Application.Orders.Consumers;

/// <summary>
/// Simulated payment gateway consumer for ProcessCardPayment.
/// Replace or move this to a dedicated Payment microservice when integrating a real payment provider (e.g., Stripe, VNPay).
/// </summary>
public class ProcessCardPaymentConsumer(
    ILogger<ProcessCardPaymentConsumer> logger
) : IConsumer<ProcessCardPayment>
{
    public async Task Consume(ConsumeContext<ProcessCardPayment> context)
    {
        logger.LogInformation("Processing card payment for order {OrderId}...", context.Message.OrderId);

        // Simulated payment gateway success
        await context.Publish(new PaymentSuccessful(context.Message.OrderId), context.CancellationToken);
    }
}
