using ShoppingWeb.Users.Domain;

namespace ShoppingWeb.Users.Application.Common.DTOs;

public record UserDto(
    Guid Id,
    string Username,
    string Email,
    string Nickname,
    string PhoneNumber,
    string AvatarUrl,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    List<Address>? Addresses = null,
    string Role = UserRoles.Customer
);

public record AuthResponseDto(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAtUtc,
    UserDto User
);
