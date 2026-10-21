using MediatR;
using ShoppingWeb.Cart.Application.Common.DTOs;

namespace ShoppingWeb.Cart.Application.Carts.Commands.UpdateCartItem;

public record UpdateCartItemCommand(
    Guid UserId,
    Guid ProductId,
    int Quantity
) : IRequest<CartDto?>;
