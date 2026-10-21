using MediatR;
using ShoppingWeb.Users.Application.Common.DTOs;

namespace ShoppingWeb.Users.Application.Users.Commands.UpdateUser;

public record UpdateUserCommand(
    Guid Id,
    string? Nickname,
    string? PhoneNumber,
    string? AvatarUrl
) : IRequest<UserDto?>;
