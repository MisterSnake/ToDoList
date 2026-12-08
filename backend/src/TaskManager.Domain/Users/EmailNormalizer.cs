namespace TaskManager.Domain.Users;

/// <summary>The one definition of when two email addresses identify the same account.</summary>
public static class EmailNormalizer
{
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
