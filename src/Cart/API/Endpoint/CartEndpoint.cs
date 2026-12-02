using System.Security.Claims;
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
                            .WithTags("Cart")
                            .RequireAuthorization();

        // GET /api/cart - View current user's cart
        group.MapGet("/", async (ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var result = await sender.Send(new GetCartByUserIdQuery(userId));
            return Results.Ok(result);
        })
        .WithName("GetMyCart")
        .WithDescription("Retrieve the shopping cart for the authenticated user.")
        .Produces<CartDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        // POST /api/cart/items - Add product to current user's cart
        group.MapPost("/items", async (AddCartItemRequest request, ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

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
        .WithDescription("Add a product to the authenticated user's cart.")
        .Produces<CartDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized);

        // PUT /api/cart/items/{productId} - Update product quantity in current user's cart
        group.MapPut("/items/{productId:guid}", async (Guid productId, UpdateCartItemRequest request, ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var command = new UpdateCartItemCommand(userId, productId, request.Quantity);
            var result = await sender.Send(command);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"Cart or product with ID {productId} was not found." });
        })
        .WithName("UpdateCartItemQuantity")
        .WithDescription("Update product quantity in the authenticated user's cart. Setting quantity to 0 removes the product.")
        .Produces<CartDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // DELETE /api/cart/items/{productId} - Delete product from current user's cart
        group.MapDelete("/items/{productId:guid}", async (Guid productId, ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var command = new RemoveItemFromCartCommand(userId, productId);
            var result = await sender.Send(command);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"Cart or product with ID {productId} was not found." });
        })
        .WithName("RemoveItemFromCart")
        .WithDescription("Remove a specific product from the authenticated user's cart.")
        .Produces<CartDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // DELETE /api/cart - Clear current user's entire cart
        group.MapDelete("/", async (ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var result = await sender.Send(new ClearCartCommand(userId));

            return result
                ? Results.NoContent()
                : Results.BadRequest(new { Message = "Failed to clear cart." });
        })
        .WithName("ClearCart")
        .WithDescription("Remove all items from the authenticated user's cart.")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized);
    }
}
