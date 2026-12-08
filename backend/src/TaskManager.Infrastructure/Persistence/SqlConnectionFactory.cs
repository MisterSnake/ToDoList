using System.Data.Common;
using Microsoft.Data.SqlClient;
using TaskManager.Application.Abstractions.Data;

namespace TaskManager.Infrastructure.Persistence;

/// <summary>
/// Creates the connections of the read side. Opening one is retried on transient errors, so that a paused
/// serverless database can resume without failing the request. EF Core retries the write side by itself.
/// </summary>
public sealed class SqlConnectionFactory(string connectionString) : IDbConnectionFactory
{
    // Exponential waits that add up to about one minute. The default list of transient errors applies.
    private static readonly SqlRetryLogicBaseProvider OpenRetry =
        SqlConfigurableRetryFactory.CreateExponentialRetryProvider(new SqlRetryLogicOption
        {
            NumberOfTries = 6,
            DeltaTime = TimeSpan.FromSeconds(2),
            MaxTimeInterval = TimeSpan.FromSeconds(20),
        });

    /// <summary>A configured connection that is not open yet.</summary>
    public SqlConnection CreateConnection() => new(connectionString) { RetryLogicProvider = OpenRetry };

    public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = CreateConnection();

        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
