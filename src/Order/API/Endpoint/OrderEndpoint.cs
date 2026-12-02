using System.Security.Claims;
using MediatR;
using SharedContracts;
using ShoppingWeb.Ordering.Application.Common.DTOs;
using ShoppingWeb.Ordering.Application.Common.Models;
using ShoppingWeb.Ordering.Application.Orders.Commands.AddOrderDetail;
using ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;
using ShoppingWeb.Ordering.Application.Orders.Commands.DeleteOrder;
using ShoppingWeb.Ordering.Application.Orders.Commands.DeleteOrderDetail;
using ShoppingWeb.Ordering.Application.Orders.Commands.UpdateOrder;
using ShoppingWeb.Ordering.Application.Orders.Queries.GetOrder;
using ShoppingWeb.Ordering.Application.Orders.Queries.GetOrderById;
using ShoppingWeb.Ordering.Application.Orders.Queries.GetOrdersByUserId;

namespace ShoppingWeb.Ordering.API.OrderEndpoint;

public record CreateOrderRequest(
    PaymentMethod PaymentMethod = PaymentMethod.CreditCard,
    List<Guid>? SelectedProductIds = null
);

public static class OrderEndpoint
{
    public static void MapOrderEndpoint(this IEndpointRouteBuilder endpoint)
    {
        var group = endpoint.MapGroup("/api/order")
                            .WithTags("Orders");

        const int defaultPageSize = 10;

        // GET /api/order?pageNumber=1&pageSize=10 (Admin: get all orders)
        group.MapGet("/", async (int? pageNumber, int? pageSize, ISender sender) =>
        {
            var result = await sender.Send(new GetOrderQuery(
                PageSize: pageSize ?? defaultPageSize,
                PageNumber: pageNumber ?? 1
            ));
            return Results.Ok(result);
        })
        .RequireAuthorization(p => p.RequireRole("Admin"))
        .WithName("GetOrders")
        .Produces<PageResult<OrderDTO>>(StatusCodes.Status200OK);

        // GET /api/order/my-orders (Authenticated user's own orders)
        group.MapGet("/my-orders", async (int? pageNumber, int? pageSize, ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var query = new GetOrdersByUserIdQuery(
                UserId: userId,
                PageNumber: pageNumber ?? 1,
                PageSize: pageSize ?? defaultPageSize
            );
            var result = await sender.Send(query);
            return Results.Ok(result);
        })
        .RequireAuthorization()
        .WithName("GetMyOrders")
        .WithDescription("Read-only view of all orders belonging to the authenticated user.")
        .Produces<PageResult<OrderDTO>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        // GET /api/order/{id:guid} (Owner or Admin)
        group.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var result = await sender.Send(new GetOrderByIdQuery(id));
            if (result is null)
                return Results.NotFound(new { Message = $"Order with ID {id} was not found." });

            if (result.UserId != userId && !user.IsAdmin())
                return Results.Forbid();

            return Results.Ok(result);
        })
        .RequireAuthorization()
        .WithName("GetOrderById")
        .Produces<OrderDTO>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound);

        // POST /api/order (Create order from authenticated user's cart)
        group.MapPost("/", async (CreateOrderRequest request, ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var command = new CreateOrderCommand(userId, request.PaymentMethod, request.SelectedProductIds);
            var result = await sender.Send(command);

            return result.IsSuccess
                ? Results.Created($"/api/order/{result.Value}", new { Id = result.Value })
                : result.ToProblemResult();
        })
        .RequireAuthorization()
        .WithName("CreateOrder")
        .Produces(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        // POST /api/order/{id:guid}/adddetails (Admin)
        group.MapPost("/{id:guid}/adddetails", async (Guid id, List<ProductInOrderDTO> products, ISender sender) =>
        {
            var result = await sender.Send(new AddOrderDetailCommand(id, products));
            return result
                ? Results.Ok(true)
                : Results.BadRequest(new { Message = "Failed to add products to order." });
        })
        .RequireAuthorization(p => p.RequireRole("Admin"))
        .WithName("AddOrderDetail")
        .Produces<bool>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // DELETE /api/order/{id:guid}/details/{productId:guid} (Admin)
        group.MapDelete("/{id:guid}/details/{productId:guid}", async (Guid id, Guid productId, ISender sender) =>
        {
            var result = await sender.Send(new DeleteOrderDetailCommand(id, productId));
            return result
                ? Results.NoContent()
                : Results.NotFound(new { Message = "Order or product in order not found." });
        })
        .RequireAuthorization(p => p.RequireRole("Admin"))
        .WithName("DeleteOrderDetail")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        // PUT /api/order/{id:guid} (Admin: Update status/total)
        group.MapPut("/{id:guid}", async (Guid id, UpdateOrderCommand command, ISender sender) =>
        {
            if (id != command.Id)
            {
                return Results.BadRequest(new { Message = "Route ID does not match request body ID." });
            }

            var result = await sender.Send(command);
            return result
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"Order with ID {id} was not found or could not be updated." });
        })
        .RequireAuthorization(p => p.RequireRole("Admin"))
        .WithName("UpdateOrder")
        .Produces<bool>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound);

        // DELETE /api/order/{id:guid} (Admin: Cancel/Delete order)
        group.MapDelete("/{id:guid}", async (Guid id, ISender sender) =>
        {
            var result = await sender.Send(new DeleteOrderCommand(id));
            return result
                ? Results.NoContent()
                : Results.NotFound(new { Message = $"Order with ID {id} was not found." });
        })
        .RequireAuthorization(p => p.RequireRole("Admin"))
        .WithName("DeleteOrder")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);
    }
}
