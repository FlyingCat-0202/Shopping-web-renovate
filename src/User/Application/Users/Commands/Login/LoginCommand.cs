using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SharedContracts;
using ShoppingWeb.Users.Application.Common.DTOs;
using ShoppingWeb.Users.Application.Common.Security;
using ShoppingWeb.Users.Domain;
using ShoppingWeb.Users.Infrastructure;

namespace ShoppingWeb.Users.Application.Users.Commands.Login;

public record LoginCommand(string Email, string Password) : IRequest<Result<AuthResponseDto>>;

public class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Invalid email format.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.");
    }
}

public class LoginHandler(
    UserDbContext dbContext,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator tokenGenerator
) : IRequestHandler<LoginCommand, Result<AuthResponseDto>>
{
    private const int RefreshTokenDays = 7;

    public async Task<Result<AuthResponseDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null || !passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            return Result<AuthResponseDto>.Failure(new Error(
                "Auth.InvalidCredentials",
                "Invalid email or password.",
                ErrorType.Unauthorized));
        }

        var (accessToken, expiresAtUtc) = tokenGenerator.GenerateAccessToken(user);
        var rawRefreshToken = tokenGenerator.GenerateRefreshToken();
        var refreshTokenHash = tokenGenerator.HashToken(rawRefreshToken);

        var refreshEntity = Domain.RefreshToken.Create(
            user.Id,
            refreshTokenHash,
            DateTime.UtcNow.AddDays(RefreshTokenDays));

        dbContext.RefreshTokens.Add(refreshEntity);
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
            rawRefreshToken,
            expiresAtUtc,
            userDto));
    }
}
