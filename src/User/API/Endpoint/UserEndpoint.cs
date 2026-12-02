using MediatR;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Application.Common.Models;
using ShoppingWeb.Users.Application.Users.Commands.ChangePassword;
using ShoppingWeb.Users.Application.Users.Commands.CreateUser;
using ShoppingWeb.Users.Application.Users.Commands.DeleteUser;
using ShoppingWeb.Users.Application.Users.Commands.Login;
using ShoppingWeb.Users.Application.Users.Commands.RefreshToken;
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

public record LoginRequest(
    string Email,
    string Password
);

public record RefreshTokenRequest(
    string? RefreshToken = null
);

public static class UserEndpoint
{
    private const string RefreshTokenCookieName = "refreshToken";

    public static void MapUserEndpoint(this IEndpointRouteBuilder endpoint)
    {
        var group = endpoint.MapGroup("/api/user")
                            .WithTags("Users");

        const int defaultPageSize = 10;

        // POST /api/user/login
        group.MapPost("/login", async (LoginRequest request, HttpContext httpContext, ISender sender) =>
        {
            var result = await sender.Send(new LoginCommand(request.Email, request.Password));
            if (result.IsFailure)
                return result.ToProblemResult();

            SetRefreshTokenCookie(httpContext, result.Value!.RefreshToken);
            return Results.Ok(result.Value);
        })
        .AllowAnonymous()
        .WithName("Login")
        .Produces<AuthResponseDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        // POST /api/user/refresh
        group.MapPost("/refresh", async (RefreshTokenRequest? request, HttpContext httpContext, ISender sender) =>
        {
            var token = !string.IsNullOrWhiteSpace(request?.RefreshToken)
                ? request.RefreshToken
                : httpContext.Request.Cookies[RefreshTokenCookieName] ?? string.Empty;

            var result = await sender.Send(new RefreshTokenCommand(token));
            if (result.IsFailure)
                return result.ToProblemResult();

            SetRefreshTokenCookie(httpContext, result.Value!.RefreshToken);
            return Results.Ok(result.Value);
        })
        .AllowAnonymous()
        .WithName("RefreshToken")
        .Produces<AuthResponseDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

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
        .RequireAuthorization(p => p.RequireRole(UserRoles.Admin))
        .WithName("GetUsers")
        .Produces<PageResult<UserDto>>(StatusCodes.Status200OK);

        // GET /api/user/{id} (Returns user including their structured addresses)
        group.MapGet("/{id:guid}", async (Guid id, System.Security.Claims.ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var callerId))
                return Results.Unauthorized();
            if (callerId != id && !user.IsAdmin())
                return Results.Forbid();

            var query = new GetUserByIdQuery(id);
            var result = await sender.Send(query);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"User with ID {id} was not found." });
        })
        .RequireAuthorization()
        .WithName("GetUserById")
        .Produces<UserDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // POST /api/user (Public registration -> Customer role)
        group.MapPost("/", async (CreateUserCommand command, ISender sender) =>
        {
            var result = await sender.Send(command);

            return result is not null
                ? Results.Created($"/api/user/{result.Id}", result)
                : Results.Conflict(new { Message = "Username or email is already in use." });
        })
        .AllowAnonymous()
        .WithName("CreateUser")
        .Produces<UserDto>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status409Conflict);

        // PUT /api/user/{id} (Update profile and/or addresses)
        group.MapPut("/{id:guid}", async (Guid id, UpdateUserProfileRequest request, System.Security.Claims.ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var callerId))
                return Results.Unauthorized();
            if (callerId != id && !user.IsAdmin())
                return Results.Forbid();

            var command = new UpdateUserCommand(id, request.Nickname, request.PhoneNumber, request.AvatarUrl, request.Addresses);
            var result = await sender.Send(command);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"User with ID {id} was not found." });
        })
        .RequireAuthorization()
        .WithName("UpdateUser")
        .WithDescription("Update user profile and structured addresses (stored in JSON column).")
        .Produces<UserDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // PUT /api/user/{id}/addresses (Directly set user addresses)
        group.MapPut("/{id:guid}/addresses", async (Guid id, List<Address> addresses, System.Security.Claims.ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var callerId))
                return Results.Unauthorized();
            if (callerId != id && !user.IsAdmin())
                return Results.Forbid();

            var command = new UpdateUserCommand(id, null, null, null, addresses);
            var result = await sender.Send(command);

            return result is not null
                ? Results.Ok(result)
                : Results.NotFound(new { Message = $"User with ID {id} was not found." });
        })
        .RequireAuthorization()
        .WithName("UpdateUserAddresses")
        .WithDescription("Update user structured addresses directly stored in the Users table JSON column.")
        .Produces<UserDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // PUT /api/user/{id}/change-password
        group.MapPut("/{id:guid}/change-password", async (Guid id, ChangePasswordRequest request, System.Security.Claims.ClaimsPrincipal user, ISender sender) =>
        {
            if (!user.TryGetUserId(out var callerId))
                return Results.Unauthorized();
            if (callerId != id && !user.IsAdmin())
                return Results.Forbid();

            var command = new ChangePasswordCommand(id, request.CurrentPassword, request.NewPassword);
            var result = await sender.Send(command);

            return result
                ? Results.Ok(new { Message = "Password changed successfully." })
                : Results.BadRequest(new { Message = "Invalid current password or user not found." });
        })
        .RequireAuthorization()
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
        .RequireAuthorization(p => p.RequireRole(UserRoles.Admin))
        .WithName("DeleteUser")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);
    }

    private static void SetRefreshTokenCookie(HttpContext httpContext, string refreshToken)
    {
        httpContext.Response.Cookies.Append(RefreshTokenCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(7),
            Path = "/api/user/refresh"
        });
    }
}
