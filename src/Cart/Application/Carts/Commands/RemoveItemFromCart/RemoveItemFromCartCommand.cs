using MediatR;
using ShoppingWeb.Cart.Application.Common.DTOs;

namespace ShoppingWeb.Cart.Application.Carts.Commands.RemoveItemFromCart;

public record RemoveItemFromCartCommand(
    Guid UserId,
    Guid ProductId
) : IRequest<CartDto?>;
