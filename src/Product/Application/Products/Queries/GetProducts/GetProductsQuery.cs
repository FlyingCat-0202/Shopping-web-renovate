namespace Application.Products.Queries.GetProducts;

using Application.Common.DTOs;
using Application.Common.Models;
using MediatR;

public record GetProductsQuery(
    int PageNumber = 1,
    int PageSize = 10
) : IRequest<PagedResult<ProductDto>>;
