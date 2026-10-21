using MediatR;
using ShoppingWeb.Ordering.Application.Common.DTOs;
using ShoppingWeb.Ordering.Application.Common.Models;
using ShoppingWeb.Ordering.Domain;

namespace ShoppingWeb.Ordering.Application.Orders.Queries.GetOrder;

public record GetOrderQuery(
    int PageSize,
    int PageNumber
) : IRequest<PageResult<OrderDTO>>;
