namespace ShoppingWeb.Ordering.Application.Common.DTOs;

public record ProductInOrderDTO(
    Guid Id,
    string Name,
    decimal UnitPrice,
    int Quantity,
    decimal TotalPrice
);
