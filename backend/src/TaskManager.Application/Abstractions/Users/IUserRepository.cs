using TaskManager.Domain.Users;

namespace TaskManager.Application.Abstractions.Users;

/// <summary>The write side of account storage.</summary>
public interface IUserRepository
{
    /// <summary>
    /// Saves the user unless an account with the same normalized email exists, in which case nothing is changed
    /// and <c>false</c> is returned. Safe under concurrent calls.
    /// </summary>
    Task<bool> TryAddAsync(User user, CancellationToken cancellationToken = default);
}
