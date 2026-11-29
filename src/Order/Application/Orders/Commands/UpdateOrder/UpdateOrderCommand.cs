using MediatR;
using ShoppingWeb.Ordering.Domain;
using System.Runtime.CompilerServices;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.UpdateOrder;

public record UpdateOrderCommand(
    Guid Id,
    DateTime CreatedAt,
    decimal Total,
    OrderStatus Status,
    bool IsPaid
) : IRequest<bool>;
