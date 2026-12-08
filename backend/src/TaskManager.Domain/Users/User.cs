namespace TaskManager.Domain.Users;

/// <summary>A registered account.</summary>
public sealed class User
{
    private User(
        Guid id,
        string email,
        string normalizedEmail,
        string displayName,
        string passwordHash,
        DateTimeOffset createdAt)
    {
        Id = id;
        Email = email;
        NormalizedEmail = normalizedEmail;
        DisplayName = displayName;
        PasswordHash = passwordHash;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    /// <summary>The email as the user typed it, trimmed.</summary>
    public string Email { get; private set; }

    /// <summary>The unique key of the account; see <see cref="EmailNormalizer"/>.</summary>
    public string NormalizedEmail { get; private set; }

    public string DisplayName { get; private set; }

    public string PasswordHash { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Creates a new account. Input must already be validated and the password already hashed.</summary>
    public static User Create(string email, string displayName, string passwordHash, DateTimeOffset createdAt) =>
        new(
            Guid.CreateVersion7(),
            email.Trim(),
            EmailNormalizer.Normalize(email),
            displayName.Trim(),
            passwordHash,
            createdAt);
}
