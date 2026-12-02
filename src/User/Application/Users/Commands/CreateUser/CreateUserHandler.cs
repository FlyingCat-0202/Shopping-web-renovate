using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Application.Common.Security;
using ShoppingWeb.Users.Domain;
using ShoppingWeb.Users.Infrastructure;

namespace ShoppingWeb.Users.Application.Users.Commands.CreateUser;

public class CreateUserHandler(
    UserDbContext dbContext,
    IPasswordHasher passwordHasher,
    IDistributedCache cache,
    ILogger<CreateUserHandler> logger
) : IRequestHandler<CreateUserCommand, UserDto?>
{
    public async Task<UserDto?> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var normalizedUsername = request.Username.Trim().ToLowerInvariant();
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();

            var exists = await dbContext.Users
                .AnyAsync(u => u.Username == normalizedUsername || u.Email == normalizedEmail, cancellationToken);

            if (exists)
            {
                logger.LogWarning("Username {Username} or email {Email} already exists.", request.Username, request.Email);
                return null;
            }

            var passwordHash = passwordHasher.HashPassword(request.Password);

            var user = User.Create(
                username: request.Username,
                passwordHash: passwordHash,
                email: request.Email,
                nickname: request.Nickname,
                phoneNumber: request.PhoneNumber,
                avatarUrl: request.AvatarUrl,
                addresses: request.Addresses
            );

            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                await cache.RemoveAsync("users:all", cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to invalidate user cache after creating user.");
            }

            return new UserDto(
                user.Id,
                user.Username,
                user.Email,
                user.Nickname,
                user.PhoneNumber,
                user.AvatarUrl,
                user.CreatedAt,
                user.UpdatedAt,
                user.Addresses,
                user.Role
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while creating user {Username}", request.Username);
            return null;
        }
    }
}
