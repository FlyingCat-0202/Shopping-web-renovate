using MediatR;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Domain;

namespace ShoppingWeb.Users.Application.Users.Commands.CreateUser;

public record CreateUserCommand(
    string Username,
    string Password,
    string Email,
    string? Nickname = null,
    string? PhoneNumber = null,
    string? AvatarUrl = null,
    List<Address>? Addresses = null
) : IRequest<UserDto?>;
