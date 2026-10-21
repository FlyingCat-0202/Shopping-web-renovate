namespace ShoppingWeb.Users.Domain;

public record Address(
    string Street,
    string City,
    string? State = null,
    string? Country = null,
    string? ZipCode = null,
    bool IsDefault = false
);

public class User
{
    public Guid Id { get; private set; }
    public string Username { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string Nickname { get; private set; } = string.Empty;
    public string AvatarUrl { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public List<Address> Addresses { get; private set; } = new();

    private User() { }

    public static User Create(
        string username,
        string passwordHash,
        string email,
        string? nickname = null,
        string? phoneNumber = null,
        string? avatarUrl = null,
        List<Address>? addresses = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            Email = email.Trim().ToLowerInvariant(),
            Nickname = nickname?.Trim() ?? username.Trim(),
            PhoneNumber = phoneNumber?.Trim() ?? string.Empty,
            AvatarUrl = avatarUrl?.Trim() ?? string.Empty,
            CreatedAt = DateTime.UtcNow,
            Addresses = addresses ?? new()
        };

        return user;
    }

    public void UpdateProfile(string? nickname, string? phoneNumber, string? avatarUrl, List<Address>? addresses = null)
    {
        if (!string.IsNullOrWhiteSpace(nickname))
        {
            Nickname = nickname.Trim();
        }

        if (phoneNumber is not null)
        {
            PhoneNumber = phoneNumber.Trim();
        }

        if (avatarUrl is not null)
        {
            AvatarUrl = avatarUrl.Trim();
        }

        if (addresses is not null)
        {
            Addresses = addresses;
        }

        UpdatedAt = DateTime.UtcNow;
    }

    public void ChangeEmail(string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        Email = email.Trim().ToLowerInvariant();
        UpdatedAt = DateTime.UtcNow;
    }

    public void ChangePassword(string newPasswordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPasswordHash);
        PasswordHash = newPasswordHash;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetAddresses(List<Address> addresses)
    {
        Addresses = addresses ?? new();
        UpdatedAt = DateTime.UtcNow;
    }
}
