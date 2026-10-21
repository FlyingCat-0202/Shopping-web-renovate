using MediatR;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Application.Common.Models;
using ShoppingWeb.Users.Application.Users.Commands.ChangePassword;
using ShoppingWeb.Users.Application.Users.Commands.CreateUser;
using ShoppingWeb.Users.Application.Users.Commands.DeleteUser;
using ShoppingWeb.Users.Application.Users.Commands.UpdateUser;
using ShoppingWeb.Users.Application.Users.Queries.GetUserById;
using ShoppingWeb.Users.Application.Users.Queries.GetUsers;
using ShoppingWeb.Users.Domain;

namespace ShoppingWeb.Users.API.Endpoint;

public record UpdateUserProfileRequest(
    string? Nickname,
    string? PhoneNumber,
    string? AvatarUrl,
    List<Address>? Addresses = null
);

public record ChangePasswordRequest(
    string CurrentPassword,
    string NewPassword
);

public static class UserEndpoint
{
    public static void MapUserEndpoint(this IEndpointRouteBuilder endpoint)
    {
        var group = endpoint.MapGroup("/api/user")
                            .WithTags("Users");

        const int defaultPageSize = 10;

        // GET /api/user?pageNumber=1&pageSize=10
        group.MapGet("/", async (int? pageNumber, int? pageSize, ISender sender) =>
        {
            var query = new GetUsersQuery(
                PageNumber: pageNumber ?? 1,
                PageSize: pageSize ?? defaultPageSize
            );
            var result = await sender.Send(query);
            return Results.Ok(result);
        })
        .WithName("GetUsers")
        .Produces<PageResult<UserDto>>(StatusCodes.Status200OK);

        // GET /api/user/{id} (Returns user including their structured addresses)
        group.MapGet("/{id:guid}", async (Guid id, ISender sender) =>
        {
            var query = new GetUserByIdQuery(id);
            var result = await sender.Send(query);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"User with ID {id} was not found." });
        })
        .WithName("GetUserById")
        .Produces<UserDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // POST /api/user
        group.MapPost("/", async (CreateUserCommand command, ISender sender) =>
        {
            var result = await sender.Send(command);

            return result is not null
                ? Results.Created($"/api/user/{result.Id}", result)
                : Results.BadRequest(new { Message = "Username or email is already in use, or invalid input." });
        })
        .WithName("CreateUser")
        .Produces<UserDto>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        // PUT /api/user/{id} (Update profile and/or addresses)
        group.MapPut("/{id:guid}", async (Guid id, UpdateUserProfileRequest request, ISender sender) =>
        {
            var command = new UpdateUserCommand(id, request.Nickname, request.PhoneNumber, request.AvatarUrl, request.Addresses);
            var result = await sender.Send(command);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"User with ID {id} was not found." });
        })
        .WithName("UpdateUser")
        .WithDescription("Update user profile and structured addresses (stored in JSON column).")
        .Produces<UserDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // PUT /api/user/{id}/addresses (Directly set user addresses)
        group.MapPut("/{id:guid}/addresses", async (Guid id, List<Address> addresses, ISender sender) =>
        {
            var command = new UpdateUserCommand(id, null, null, null, addresses);
            var result = await sender.Send(command);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"User with ID {id} was not found." });
        })
        .WithName("UpdateUserAddresses")
        .WithDescription("Update user structured addresses directly stored in the Users table JSON column.")
        .Produces<UserDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // PUT /api/user/{id}/change-password
        group.MapPut("/{id:guid}/change-password", async (Guid id, ChangePasswordRequest request, ISender sender) =>
        {
            var command = new ChangePasswordCommand(id, request.CurrentPassword, request.NewPassword);
            var result = await sender.Send(command);

            return result
                ? Results.Ok(new { Message = "Password changed successfully." })
                : Results.BadRequest(new { Message = "Invalid current password or user not found." });
        })
        .WithName("ChangePassword")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // DELETE /api/user/{id}
        group.MapDelete("/{id:guid}", async (Guid id, ISender sender) =>
        {
            var command = new DeleteUserCommand(id);
            var result = await sender.Send(command);

            return result
                ? Results.NoContent()
                : Results.NotFound(new { Message = $"User with ID {id} was not found." });
        })
        .WithName("DeleteUser")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);
    }
}
