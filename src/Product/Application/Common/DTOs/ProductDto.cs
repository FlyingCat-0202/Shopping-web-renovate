namespace Application.Common.DTOs;

public record ProductDto(
    Guid Id,
    string Name,
    string? ImgUrl,
    string? Description,
    decimal Price,
    int InStock,
    bool IsActive,
    Guid CategoryId
);
