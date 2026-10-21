using MediatR;
using ShoppingWeb.Users.Application.Common.DTOs;

namespace ShoppingWeb.Users.Application.Users.Queries.GetUserById;

public record GetUserByIdQuery(Guid Id) : IRequest<UserDto?>;
