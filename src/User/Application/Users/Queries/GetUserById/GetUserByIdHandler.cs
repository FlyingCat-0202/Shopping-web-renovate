using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Infrastructure;
using System.Text.Json;

namespace ShoppingWeb.Users.Application.Users.Queries.GetUserById;

public class GetUserByIdHandler(
    UserDbContext dbContext,
    IDistributedCache cache,
    ILogger<GetUserByIdHandler> logger
) : IRequestHandler<GetUserByIdQuery, UserDto?>
{
    public async Task<UserDto?> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        var cacheKey = $"users:{request.Id}";

        try
        {
            var cachedData = await cache.GetStringAsync(cacheKey, cancellationToken);
            if (!string.IsNullOrEmpty(cachedData))
            {
                var cachedUser = JsonSerializer.Deserialize<UserDto>(cachedData);
                if (cachedUser is not null)
                {
                    return cachedUser;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read cache for user {Id}", request.Id);
        }

        try
        {
            var user = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.Id == request.Id)
                .Select(u => new UserDto(
                    u.Id,
                    u.Username,
                    u.Email,
                    u.Nickname,
                    u.PhoneNumber,
                    u.AvatarUrl,
                    u.CreatedAt,
                    u.UpdatedAt,
                    u.Addresses,
                    u.Role
                ))
                .FirstOrDefaultAsync(cancellationToken);

            if (user is not null)
            {
                try
                {
                    var options = new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
                    };
                    await cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(user), options, cancellationToken);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to cache user {Id}", request.Id);
                }
            }

            return user;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error retrieving user {Id}", request.Id);
            return null;
        }
    }
}
