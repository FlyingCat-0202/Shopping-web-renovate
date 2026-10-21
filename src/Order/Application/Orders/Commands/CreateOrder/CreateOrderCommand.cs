using MediatR;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;

public record CreateOrderCommand(
    Guid UserId = default,
    decimal Total = 0
) : IRequest<bool>;
