using ShoppingWeb.Ordering.Domain;

namespace ShoppingWeb.Ordering.Application.Common.DTOs;

public record OrderDTO(
    Guid Id,
    Guid UserId,
    DateTime CreatedAt,
    decimal Total,
    OrderStatus Status,
    List<ProductInOrderDTO> Products
);
