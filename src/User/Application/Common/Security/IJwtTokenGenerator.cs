using ShoppingWeb.Users.Domain;

namespace ShoppingWeb.Users.Application.Common.Security;

public interface IJwtTokenGenerator
{
    (string AccessToken, DateTime ExpiresAtUtc) GenerateAccessToken(User user);
    string GenerateRefreshToken();
    string HashToken(string token);
}
