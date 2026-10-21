using MediatR;
using ShoppingWeb.Cart.Application.Carts.Commands.AddItemToCart;
using ShoppingWeb.Cart.Application.Carts.Commands.ClearCart;
using ShoppingWeb.Cart.Application.Carts.Commands.RemoveItemFromCart;
using ShoppingWeb.Cart.Application.Carts.Commands.UpdateCartItem;
using ShoppingWeb.Cart.Application.Carts.Queries.GetCartByUserId;
using ShoppingWeb.Cart.Application.Common.DTOs;

namespace ShoppingWeb.Cart.API.Endpoint;

public record AddCartItemRequest(
    Guid ProductId,
    string ProductName,
    decimal UnitPrice,
    int Quantity = 1
);

public record UpdateCartItemRequest(
    int Quantity
);

public static class CartEndpoint
{
    public static void MapCartEndpoint(this IEndpointRouteBuilder endpoint)
    {
        var group = endpoint.MapGroup("/api/cart")
                            .WithTags("Cart");

        // GET /api/cart/{userId} - View user's cart
        group.MapGet("/{userId:guid}", async (Guid userId, ISender sender) =>
        {
            var query = new GetCartByUserIdQuery(userId);
            var result = await sender.Send(query);
            return Results.Ok(result);
        })
        .WithName("GetCartByUserId")
        .WithDescription("Retrieve the shopping cart for a specific user. Each user has exactly 1 cart.")
        .Produces<CartDto>(StatusCodes.Status200OK);

        // POST /api/cart/{userId}/items - Add product to cart
        group.MapPost("/{userId:guid}/items", async (Guid userId, AddCartItemRequest request, ISender sender) =>
        {
            var command = new AddItemToCartCommand(
                userId,
                request.ProductId,
                request.ProductName,
                request.UnitPrice,
                request.Quantity
            );
            var result = await sender.Send(command);

            return result is not null
                ? Results.Ok(result)
                : Results.BadRequest(new { Message = "Failed to add product to cart." });
        })
        .WithName("AddItemToCart")
        .WithDescription("Add a product to the user's cart. If the product already exists in the cart, its quantity is increased.")
        .Produces<CartDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // PUT /api/cart/{userId}/items/{productId} - Update product quantity in cart
        group.MapPut("/{userId:guid}/items/{productId:guid}", async (Guid userId, Guid productId, UpdateCartItemRequest request, ISender sender) =>
        {
            var command = new UpdateCartItemCommand(userId, productId, request.Quantity);
            var result = await sender.Send(command);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"Cart or product with ID {productId} was not found." });
        })
        .WithName("UpdateCartItemQuantity")
        .WithDescription("Update product quantity in the user's cart. Setting quantity to 0 removes the product.")
        .Produces<CartDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // DELETE /api/cart/{userId}/items/{productId} - Delete product from cart
        group.MapDelete("/{userId:guid}/items/{productId:guid}", async (Guid userId, Guid productId, ISender sender) =>
        {
            var command = new RemoveItemFromCartCommand(userId, productId);
            var result = await sender.Send(command);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"Cart or product with ID {productId} was not found." });
        })
        .WithName("RemoveItemFromCart")
        .WithDescription("Remove a specific product from the user's cart.")
        .Produces<CartDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // DELETE /api/cart/{userId} - Clear entire cart
        group.MapDelete("/{userId:guid}", async (Guid userId, ISender sender) =>
        {
            var command = new ClearCartCommand(userId);
            var result = await sender.Send(command);

            return result
                ? Results.NoContent()
                : Results.BadRequest(new { Message = "Failed to clear cart." });
        })
        .WithName("ClearCart")
        .WithDescription("Remove all items from the user's cart.")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status400BadRequest);
    }
}
