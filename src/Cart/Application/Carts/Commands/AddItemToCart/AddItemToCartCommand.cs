using MediatR;
using ShoppingWeb.Cart.Application.Common.DTOs;

namespace ShoppingWeb.Cart.Application.Carts.Commands.AddItemToCart;

public record AddItemToCartCommand(
    Guid UserId,
    Guid ProductId,
    string ProductName,
    decimal UnitPrice,
    int Quantity = 1
) : IRequest<CartDto?>;
