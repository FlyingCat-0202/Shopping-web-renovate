using Microsoft.AspNetCore.Identity;
using ShoppingWeb.Users.Domain;

namespace ShoppingWeb.Users.Application.Common.Security;

public class AspNetIdentityPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string HashPassword(string password)
    {
        // Null is passed because User instance is not strictly required for hashing
        return _hasher.HashPassword(null!, password);
    }

    public bool VerifyPassword(string password, string passwordHash)
    {
        var result = _hasher.VerifyHashedPassword(null!, passwordHash, password);
        return result == PasswordVerificationResult.Success
            || result == PasswordVerificationResult.SuccessRehashNeeded;
    }
}
