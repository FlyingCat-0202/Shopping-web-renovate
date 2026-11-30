using MediatR;

namespace ShoppingWeb.Cart.Application.Carts.Commands.RemovePurchasedItems;

public record RemovePurchasedItemsCommand(Guid UserId, List<Guid> ProductIds) : IRequest<bool>;
