using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application.Abstractions.Data;
using TaskManager.Infrastructure;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public class DataAccessTests(PostgresContainerFixture postgres)
{
    [Fact]
    public async Task Database_schema_is_created_by_the_initial_migration()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var provider = BuildProvider();
        await using var connection = await provider.GetRequiredService<IDbConnectionFactory>()
            .OpenConnectionAsync(cancellationToken);

        var migrations = await connection.QueryAsync<string>(new CommandDefinition(
            """SELECT "MigrationId" FROM "__EFMigrationsHistory" """,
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

    private ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = postgres.ConnectionString,
            })
            .Build();

        return new ServiceCollection().AddInfrastructure(configuration).BuildServiceProvider(validateScopes: true);
    }
}
