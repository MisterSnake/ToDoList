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
    /// <summary>SqlException number of "Connection Timeout Expired", which SqlClient does not retry by default.</summary>
    public const int ConnectionTimeoutErrorNumber = -2;

    // SqlClient's default transient errors, plus the connection timeout: a paused serverless database holds the
    // login while it resumes, and the attempt then ends with this error. Each attempt may last as long as the
    // connect timeout (60 s in Azure), so there are few attempts: the worst case must stay below the 240 s the
    // platform ingress allows (see RetryBudgetTests).
    private static readonly SqlRetryLogicBaseProvider OpenRetry =
        SqlConfigurableRetryFactory.CreateExponentialRetryProvider(new SqlRetryLogicOption
        {
            NumberOfTries = 3,
            DeltaTime = TimeSpan.FromSeconds(2),
            MaxTimeInterval = TimeSpan.FromSeconds(10),
            TransientErrors =
            [
                ConnectionTimeoutErrorNumber, 0, 20, 64, 233, 997, 1204, 1205, 1222, 4060, 4221, 10053, 10054,
                10060, 10928, 10929, 40143, 40197, 40501, 40540, 40613, 49918, 49919, 49920,
            ],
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
