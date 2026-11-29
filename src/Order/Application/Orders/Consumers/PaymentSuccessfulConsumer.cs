using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedContracts;
using ShoppingWeb.Ordering.Infrastructure;
using System;
using System.Collections.Generic;
using System.Text;

namespace ShoppingWeb.Ordering.Application.Orders.Consumers;

public class PaymentSuccessfulConsumer(
    OrderDbContext dbContext,
    ILogger<PaymentSuccessfulConsumer> logger
) : IConsumer<PaymentSuccessful>
{
    public async Task Consume(ConsumeContext<PaymentSuccessful> context)
    {
        try
        {
            var order = await dbContext.Orders.FirstOrDefaultAsync(od => od.Id == context.Message.OrderId);

            if (order == null) {
                return;
            }

            order.Paid();
        }
        catch (Exception e)
        {
            logger.LogError(e, $"An error occured while changing paid status to true for order {context.Message.OrderId}");
        }
    }
}
