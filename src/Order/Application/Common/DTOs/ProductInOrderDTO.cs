namespace ShoppingWeb.Ordering.Application.Common.DTOs;

public record ProductInOrderDTO(
    Guid ProductId,
    string ProductName,
    decimal UnitPrice,
    int Quantity,
    decimal TotalPrice
);
