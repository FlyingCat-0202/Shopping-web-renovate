using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Infrastructure;

namespace ShoppingWeb.Users.Application.Users.Commands.UpdateUser;

public class UpdateUserHandler(
    UserDbContext dbContext,
    IDistributedCache cache,
    ILogger<UpdateUserHandler> logger
) : IRequestHandler<UpdateUserCommand, UserDto?>
{
    public async Task<UserDto?> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
            if (user is null)
            {
                logger.LogWarning("User with ID {Id} was not found for update.", request.Id);
                return null;
            }

            user.UpdateProfile(request.Nickname, request.PhoneNumber, request.AvatarUrl, request.Addresses);
            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                await cache.RemoveAsync($"users:{request.Id}", cancellationToken);
                await cache.RemoveAsync("users:all", cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to invalidate cache for user {Id}", request.Id);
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
            logger.LogError(ex, "Error occurred while updating user {Id}", request.Id);
            return null;
        }
    }
}
