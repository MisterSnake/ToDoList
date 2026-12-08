namespace TaskManager.Application.Abstractions.Users;

/// <summary>The read side of account storage.</summary>
public interface IUserCredentialsReader
{
    Task<UserCredentials?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    Task<UserSummary?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>What is needed to check a login. It must not leave the server.</summary>
public sealed record UserCredentials(Guid Id, string DisplayName, string PasswordHash);

/// <summary>A user as shown to clients.</summary>
public sealed record UserSummary(Guid Id, string DisplayName);
