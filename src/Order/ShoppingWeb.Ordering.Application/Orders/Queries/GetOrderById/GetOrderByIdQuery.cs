using MediatR;
using ShoppingWeb.Ordering.Application.Common.DTOs;
using ShoppingWeb.Ordering.Application.Common.Models;

namespace ShoppingWeb.Ordering.Application.Orders.Queries.GetOrderById;

public record GetOrderByIdQuery(
    Guid Id,
    List<ProductInOrderDTO> Products
) : IRequest<OrderDTO?>;
