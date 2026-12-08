using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application.Abstractions.Data;
using TaskManager.Infrastructure;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public class DataAccessTests(SqlServerContainerFixture sqlServer)
{
    [Fact]
    public async Task Database_schema_is_created_by_the_initial_migration()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var provider = BuildProvider();
        await using var connection = await provider.GetRequiredService<IDbConnectionFactory>()
            .OpenConnectionAsync(cancellationToken);

        var migrations = await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT MigrationId FROM __EFMigrationsHistory",
            cancellationToken: cancellationToken));

        migrations.ShouldContain(id => id.EndsWith("_InitialCreate", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Dapper_queries_run_through_the_connection_factory()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var provider = BuildProvider();
        await using var connection = await provider.GetRequiredService<IDbConnectionFactory>()
            .OpenConnectionAsync(cancellationToken);

        var result = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition("SELECT 1", cancellationToken: cancellationToken));

        result.ShouldBe(1);
    }

    // A database that does not exist yet fails with error 4060, which SQL Server and Azure SQL report as transient,
    // much like a serverless database that is still resuming.
    [Fact]
    public async Task Connections_from_the_factory_retry_transient_errors()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var name = $"resuming_{Guid.NewGuid():N}";
        // The driver's own single reconnection is turned off, so that only the factory's retry can succeed here.
        var connectionString = new SqlConnectionStringBuilder(sqlServer.ConnectionString)
        {
            InitialCatalog = name,
            ConnectRetryCount = 0,
        }.ConnectionString;
        await using var provider = InfrastructureServices.Build(connectionString);

        var opening = provider.GetRequiredService<IDbConnectionFactory>().OpenConnectionAsync(cancellationToken);
        await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
        await using (var server = new SqlConnection(sqlServer.ConnectionString))
        {
            await server.ExecuteAsync(new CommandDefinition(
                $"CREATE DATABASE {name}", cancellationToken: cancellationToken));
        }

        await using var connection = await opening;
        connection.Database.ShouldBe(name);
    }

    private ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = sqlServer.ConnectionString,
            })
            .Build();

        return new ServiceCollection().AddInfrastructure(configuration).BuildServiceProvider(validateScopes: true);
    }
}
