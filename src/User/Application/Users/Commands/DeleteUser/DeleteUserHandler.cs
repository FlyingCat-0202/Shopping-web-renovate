using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Users.Infrastructure;

namespace ShoppingWeb.Users.Application.Users.Commands.DeleteUser;

public class DeleteUserHandler(
    UserDbContext dbContext,
    IDistributedCache cache,
    ILogger<DeleteUserHandler> logger
) : IRequestHandler<DeleteUserCommand, bool>
{
    public async Task<bool> Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
            if (user is null)
            {
                logger.LogWarning("User with ID {Id} was not found for deletion.", request.Id);
                return false;
            }

            dbContext.Users.Remove(user);
            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                await cache.RemoveAsync($"users:{request.Id}", cancellationToken);
                await cache.RemoveAsync("users:all", cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to invalidate cache after deleting user {Id}", request.Id);
            }

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while deleting user {Id}", request.Id);
            return false;
        }
    }
}
