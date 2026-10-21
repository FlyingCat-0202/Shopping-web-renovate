namespace ShoppingWeb.Cart.Application.Common.DTOs;

public record CartItemDto(
    Guid ProductId,
    string ProductName,
    decimal UnitPrice,
    int Quantity,
    decimal SubTotal
);
