using MediatR;
using ShoppingWeb.Cart.Application.Common.DTOs;

namespace ShoppingWeb.Cart.Application.Carts.Queries.GetCartByUserId;

public record GetCartByUserIdQuery(Guid UserId) : IRequest<CartDto>;
