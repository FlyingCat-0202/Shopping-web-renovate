namespace Application.Products.Queries.GetProductById;

using Application.Common.DTOs;
using MediatR;

public record GetProductByIdQuery(Guid Id) : IRequest<ProductDto?>;
