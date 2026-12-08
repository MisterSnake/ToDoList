using Dapper;
using TaskManager.Application.Abstractions.Data;
using TaskManager.Application.Abstractions.Users;

namespace TaskManager.Infrastructure.Persistence.Users;

internal sealed class UserCredentialsReader(IDbConnectionFactory connectionFactory) : IUserCredentialsReader
{
    public async Task<UserCredentials?> FindByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<UserCredentials>(new CommandDefinition(
            """
            SELECT id AS Id, display_name AS DisplayName, password_hash AS PasswordHash
            FROM users
            WHERE normalized_email = @normalizedEmail
            """,
            new { normalizedEmail },
            cancellationToken: cancellationToken));
    }

    public async Task<UserSummary?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<UserSummary>(new CommandDefinition(
            "SELECT id AS Id, display_name AS DisplayName FROM users WHERE id = @id",
            new { id },
            cancellationToken: cancellationToken));
    }
}
