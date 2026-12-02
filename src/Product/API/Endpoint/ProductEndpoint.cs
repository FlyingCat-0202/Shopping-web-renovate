using Application.Common.DTOs;
using Application.Common.Models;
using Application.Products.Commands.CreateProduct;
using Application.Products.Commands.DeleteProduct;
using Application.Products.Commands.UpdateProduct;
using Application.Products.Queries.GetProductById;
using Application.Products.Queries.GetProducts;
using MediatR;

namespace API.Endpoint;

public static class ProductEndpoint
{
    public static void MapProductEndpoint(this IEndpointRouteBuilder endpoint)
    {
        var group = endpoint.MapGroup("/api/product")
                            .WithTags("Products");

        int DefaultPageSize = 10;

        group.MapGet("/", async (int? pageNumber, ISender sender) =>
        {
            var request = new GetProductsQuery
            {
                PageNumber = pageNumber ?? 1,
                PageSize = DefaultPageSize
            };
            var result = await sender.Send(request);
            return Results.Ok(result);
        })
        .WithName("GetProducts")
        .Produces<PagedResult<ProductDto>>();

        group.MapGet("/{id:guid}", async (Guid id, ISender sender) =>
        {
            var request = new GetProductByIdQuery(id);
            var result = await sender.Send(request);
            return result is not null
                   ? Results.Ok(result)
                   : Results.NotFound(new { Message = $"Product with ID {id} was not found." });
        })
        .WithName("GetProductById")
        .Produces<ProductDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", async (CreateProductCommand command, ISender sender) =>
        {
            var result = await sender.Send(command);

            return result is true
                   ? Results.Ok(new { Message = "Product was created successfully" })
                   : Results.BadRequest(new { Message = "An error occurred, product was not created successfully" });
        })
        .RequireAuthorization(p => p.RequireRole("Admin"))
        .WithName("CreateProduct")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        group.MapPut("/{id:guid}", async (Guid id, UpdateProductCommand command, ISender sender) =>
        {
            if (id != command.Id)
            {
                return Results.BadRequest(new { Message = "Route ID does not match Body ID" });
            }

            var result = await sender.Send(command);

            return result is true
                   ? Results.Ok(new { Message = "Product was updated successfully" })
                   : Results.BadRequest(new { Message = "An error occurred, product was not updated successfully" });
        })
        .RequireAuthorization(p => p.RequireRole("Admin"))
        .WithName("UpdateProduct")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        group.MapDelete("/{id:guid}", async (Guid id, ISender sender) =>
        {
            var command = new DeleteProductCommand(id);
            var result = await sender.Send(command);

            return result is true
                   ? Results.Ok(new { Message = "Product was deleted successfully" })
                   : Results.BadRequest(new { Message = "An error occurred, product was not deleted successfully" });
        })
        .RequireAuthorization(p => p.RequireRole("Admin"))
        .WithName("DeleteProduct")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);
    }
}
