using MediatR;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Application.Common.Models;

namespace ShoppingWeb.Users.Application.Users.Queries.GetUsers;

public record GetUsersQuery(
    int PageNumber = 1,
    int PageSize = 10
) : IRequest<PageResult<UserDto>>;
