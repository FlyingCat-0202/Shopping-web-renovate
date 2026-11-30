namespace ShoppingWeb.Ordering.Application.Common.Interfaces;

public record ExternalProductDto(
    Guid Id,
    string Name,
    decimal Price,
    int InStock,
    bool IsActive
);

public interface IProductService
{
    Task<ExternalProductDto?> GetProductByIdAsync(Guid productId, CancellationToken cancellationToken = default);
}
