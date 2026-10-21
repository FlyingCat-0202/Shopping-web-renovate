using MediatR;

namespace ShoppingWeb.Cart.Application.Carts.Commands.ClearCart;

public record ClearCartCommand(Guid UserId) : IRequest<bool>;
