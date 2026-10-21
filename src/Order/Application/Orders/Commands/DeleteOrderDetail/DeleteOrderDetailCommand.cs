using MediatR;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.DeleteOrderDetail;

public record DeleteOrderDetailCommand(
    Guid OrderId,
    Guid ProductId
) : IRequest<bool>;
