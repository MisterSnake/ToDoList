using Dapper;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions.Data;

namespace TaskManager.Infrastructure.Health;

/// <summary>Reports whether the database can be reached through the read path.</summary>
public sealed partial class DatabaseHealthCheck(
    IDbConnectionFactory connectionFactory,
    ILogger<DatabaseHealthCheck> logger)
    : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            await connection.ExecuteScalarAsync<int>(
                new CommandDefinition("SELECT 1", cancellationToken: cancellationToken));

            return HealthCheckResult.Healthy();
        }
        catch (Exception exception)
        {
            // The details stay in the server log: the result is exposed to anonymous callers.
            LogDatabaseUnreachable(exception);

            return HealthCheckResult.Unhealthy();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The database health check failed.")]
    private partial void LogDatabaseUnreachable(Exception exception);
}
