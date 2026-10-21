using MediatR;
using ShoppingWeb.Users.Application.Common.DTOs;

namespace ShoppingWeb.Users.Application.Users.Commands.CreateUser;

public record CreateUserCommand(
    string Username,
    string Password,
    string Email,
    string? Nickname = null,
    string? PhoneNumber = null,
    string? AvatarUrl = null
) : IRequest<UserDto?>;
