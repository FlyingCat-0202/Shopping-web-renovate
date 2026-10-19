namespace Application.Products.Commands.CreateProduct;

using MediatR;

public record CreateProductCommand(
    string Name,
    string? ImgUrl,
    string? Description,
    decimal Price,
    int InStock,
    Guid CategoryId
) : IRequest<bool>;
