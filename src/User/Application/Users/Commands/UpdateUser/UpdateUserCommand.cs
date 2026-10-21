using MediatR;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Domain;

namespace ShoppingWeb.Users.Application.Users.Commands.UpdateUser;

public record UpdateUserCommand(
    Guid Id,
    string? Nickname,
    string? PhoneNumber,
    string? AvatarUrl,
    List<Address>? Addresses = null
) : IRequest<UserDto?>;
