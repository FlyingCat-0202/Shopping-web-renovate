using MediatR;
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
        .WithName("GetOrders")
        .Produces<PageResult<OrderDTO>>(StatusCodes.Status200OK);

        // GET /api/order/{id:guid} (Get single order by ID)
        group.MapGet("/{id:guid}", async (Guid id, ISender sender) =>
        {
            var result = await sender.Send(new GetOrderByIdQuery(id));
            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"Order with ID {id} was not found." });
        })
        .WithName("GetOrderById")
        .Produces<OrderDTO>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // GET /api/order/user/{userId:guid} (User: read-only orders list)
        group.MapGet("/user/{userId:guid}", async (Guid userId, int? pageNumber, int? pageSize, ISender sender) =>
        {
            var query = new GetOrdersByUserIdQuery(
                UserId: userId,
                PageNumber: pageNumber ?? 1,
                PageSize: pageSize ?? defaultPageSize
            );
            var result = await sender.Send(query);
            return Results.Ok(result);
        })
        .WithName("GetOrdersByUser")
        .WithDescription("Read-only view of all orders belonging to a specific user.")
        .Produces<PageResult<OrderDTO>>(StatusCodes.Status200OK);

        // POST /api/order (Create order)
        group.MapPost("/", async (CreateOrderCommand? command, ISender sender) =>
        {
            var cmd = command ?? new CreateOrderCommand();
            var result = await sender.Send(cmd);
            return result != null
                ? Results.Created("/api/order", result)
                : Results.BadRequest(new { Message = "Failed to create order." });
        })
        .WithName("CreateOrder")
        .Produces<bool>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        // POST /api/order/{id:guid}/adddetails (Add products to an order)
        group.MapPost("/{id:guid}/adddetails", async (Guid id, List<ProductInOrderDTO> products, ISender sender) =>
        {
            var result = await sender.Send(new AddOrderDetailCommand(id, products));
            return result
                ? Results.Ok(true)
                : Results.BadRequest(new { Message = "Failed to add products to order." });
        })
        .WithName("AddOrderDetail")
        .Produces<bool>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // DELETE /api/order/{id:guid}/details/{productId:guid} (Remove item from order)
        group.MapDelete("/{id:guid}/details/{productId:guid}", async (Guid id, Guid productId, ISender sender) =>
        {
            var result = await sender.Send(new DeleteOrderDetailCommand(id, productId));
            return result
                ? Results.NoContent()
                : Results.NotFound(new { Message = "Order or product in order not found." });
        })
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
        .WithName("DeleteOrder")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);
    }
}
