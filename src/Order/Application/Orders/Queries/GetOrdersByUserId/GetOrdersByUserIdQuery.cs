using MediatR;
using ShoppingWeb.Ordering.Application.Common.DTOs;
using ShoppingWeb.Ordering.Application.Common.Models;

namespace ShoppingWeb.Ordering.Application.Orders.Queries.GetOrdersByUserId;

public record GetOrdersByUserIdQuery(
    Guid UserId,
    int PageNumber = 1,
    int PageSize = 10
) : IRequest<PageResult<OrderDTO>>;
