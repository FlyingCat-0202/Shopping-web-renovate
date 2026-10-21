namespace ShoppingWeb.Cart.Application.Common.DTOs;

public record CartDto(
    Guid Id,
    Guid UserId,
    List<CartItemDto> Items,
    decimal TotalPrice,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);
