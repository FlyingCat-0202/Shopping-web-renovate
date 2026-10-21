namespace ShoppingWeb.Users.Application.Common.DTOs;

public record UserDto(
    Guid Id,
    string Username,
    string Email,
    string Nickname,
    string PhoneNumber,
    string AvatarUrl,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);
