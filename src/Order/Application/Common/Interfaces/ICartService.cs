namespace ShoppingWeb.Ordering.Application.Common.Interfaces;

public record ExternalCartDto(
    Guid Id,
    Guid UserId,
    List<ExternalCartItemDto> Items,
    decimal TotalPrice
);

public record ExternalCartItemDto(
    Guid ProductId,
    string ProductName,
    decimal UnitPrice,
    int Quantity,
    decimal SubTotal
);

public interface ICartService
{
    Task<ExternalCartDto?> GetCartByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
