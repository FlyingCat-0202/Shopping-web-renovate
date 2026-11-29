using MediatR;
using SharedContracts;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;

public record CreateOrderCommand(
    Guid UserId = default,
    decimal Total = 0,
    List<OrderItemDTO> items = null!,
    PaymentMethod PaymentMethod = 0
) : IRequest<Guid?>;
