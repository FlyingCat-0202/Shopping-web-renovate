using MediatR;
using SharedContracts;

namespace ShoppingWeb.Product.Application.Products.Commands.DeductStock;

public record DeductStockCommand(
    List<OrderItemDTO> items,
    Guid OrderId
) : IRequest<bool>;
