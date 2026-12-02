using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SharedContracts;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Application.Common.Security;
using ShoppingWeb.Users.Domain;
using ShoppingWeb.Users.Infrastructure;

namespace ShoppingWeb.Users.Application.Users.Commands.RefreshToken;

public record RefreshTokenCommand(string RefreshToken) : IRequest<Result<AuthResponseDto>>;

public class RefreshTokenValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty().WithMessage("Refresh token is required.");
    }
}

public class RefreshTokenHandler(
    UserDbContext dbContext,
    IJwtTokenGenerator tokenGenerator
) : IRequestHandler<RefreshTokenCommand, Result<AuthResponseDto>>
{
    private const int RefreshTokenDays = 7;

    public async Task<Result<AuthResponseDto>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var incomingHash = tokenGenerator.HashToken(request.RefreshToken);

        var existingToken = await dbContext.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == incomingHash, cancellationToken);

        if (existingToken is null)
        {
            return Result<AuthResponseDto>.Failure(new Error(
                "Auth.InvalidRefreshToken",
                "Invalid refresh token.",
                ErrorType.Unauthorized));
        }

        // Reuse detection: an already-revoked refresh token was replayed -> revoke all active tokens for this user
        if (existingToken.IsRevoked)
        {
            var activeTokens = await dbContext.RefreshTokens
                .Where(rt => rt.UserId == existingToken.UserId && !rt.IsRevoked)
                .ToListAsync(cancellationToken);

            foreach (var token in activeTokens)
            {
                token.Revoke();
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            return Result<AuthResponseDto>.Failure(new Error(
                "Auth.RefreshTokenRevoked",
                "Refresh token has been revoked.",
                ErrorType.Unauthorized));
        }

        if (existingToken.ExpiresAt <= DateTime.UtcNow)
        {
            existingToken.Revoke();
            await dbContext.SaveChangesAsync(cancellationToken);

            return Result<AuthResponseDto>.Failure(new Error(
                "Auth.RefreshTokenExpired",
                "Refresh token has expired.",
                ErrorType.Unauthorized));
        }

        var user = existingToken.User;
        var (accessToken, expiresAtUtc) = tokenGenerator.GenerateAccessToken(user);
        var newRawRefreshToken = tokenGenerator.GenerateRefreshToken();
        var newRefreshTokenHash = tokenGenerator.HashToken(newRawRefreshToken);

        existingToken.Revoke(newRefreshTokenHash);
        dbContext.RefreshTokens.Add(Domain.RefreshToken.Create(
            user.Id,
            newRefreshTokenHash,
            DateTime.UtcNow.AddDays(RefreshTokenDays)));

        await dbContext.SaveChangesAsync(cancellationToken);

        var userDto = new UserDto(
            user.Id,
            user.Username,
            user.Email,
            user.Nickname,
            user.PhoneNumber,
            user.AvatarUrl,
            user.CreatedAt,
            user.UpdatedAt,
            user.Addresses,
            user.Role);

        return Result<AuthResponseDto>.Success(new AuthResponseDto(
            accessToken,
            newRawRefreshToken,
            expiresAtUtc,
            userDto));
    }
}
