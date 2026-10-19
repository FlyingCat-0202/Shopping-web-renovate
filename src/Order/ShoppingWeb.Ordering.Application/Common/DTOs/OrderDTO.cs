using ShoppingWeb.Ordering.Domain;

namespace ShoppingWeb.Ordering.Application.Common.DTOs;

public record OrderDTO(
    Guid Id,
    DateTime CreatedAt,
    decimal Total,
    OrderStatus Status,
    List<ProductInOrderDTO> Products
);
