using MediatR;
using ShoppingWeb.Ordering.Application.Common.DTOs;

namespace ShoppingWeb.Ordering.Application.Orders.Commands.AddOrderDetail;

public record AddOrderDetailCommand(
    Guid Id,
    List<ProductInOrderDTO> Products
) : IRequest<bool>;
