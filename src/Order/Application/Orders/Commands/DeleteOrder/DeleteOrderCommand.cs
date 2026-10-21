using MediatR;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.DeleteOrder;

public record DeleteOrderCommand(Guid Id) : IRequest<bool>;
