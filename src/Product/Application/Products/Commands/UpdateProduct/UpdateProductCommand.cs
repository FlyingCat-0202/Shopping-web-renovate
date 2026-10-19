namespace Application.Products.Commands.UpdateProduct;

using MediatR;

public record UpdateProductCommand(
    Guid Id,
    string Name,
    string? ImgUrl,
    string? Description,
    decimal Price,
    int InStock,
    Guid CategoryId
) : IRequest<bool>;
