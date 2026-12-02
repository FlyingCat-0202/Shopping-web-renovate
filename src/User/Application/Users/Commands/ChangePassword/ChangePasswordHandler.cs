using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShoppingWeb.Users.Application.Common.Security;
using ShoppingWeb.Users.Infrastructure;

namespace ShoppingWeb.Users.Application.Users.Commands.ChangePassword;

public class ChangePasswordHandler(
    UserDbContext dbContext,
    IPasswordHasher passwordHasher,
    IDistributedCache cache,
    ILogger<ChangePasswordHandler> logger
) : IRequestHandler<ChangePasswordCommand, bool>
{
    public async Task<bool> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
            if (user is null)
            {
                logger.LogWarning("User with ID {Id} was not found for password change.", request.Id);
                return false;
            }

            if (!passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            {
                logger.LogWarning("Invalid current password provided for user {Id}.", request.Id);
                return false;
            }

            var newHash = passwordHasher.HashPassword(request.NewPassword);
            user.ChangePassword(newHash);

            var activeTokens = await dbContext.RefreshTokens
                .Where(rt => rt.UserId == user.Id && !rt.IsRevoked)
                .ToListAsync(cancellationToken);
            foreach (var token in activeTokens)
            {
                token.Revoke();
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                await cache.RemoveAsync($"users:{request.Id}", cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to invalidate cache after password change for user {Id}", request.Id);
            }

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while changing password for user {Id}", request.Id);
            return false;
        }
    }
}
