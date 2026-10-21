namespace ShoppingWeb.Ordering.Application.Common.DTOs;

public record ProductInOrderDTO(
    Guid Id,
    Guid ProductId,
    string ProductName,
    decimal UnitPrice,
    int Quantity,
    decimal TotalPrice
)
{
    public string Name => ProductName;
}
