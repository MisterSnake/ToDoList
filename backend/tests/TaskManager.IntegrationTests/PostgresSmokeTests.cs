using Npgsql;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public class PostgresSmokeTests(PostgresContainerFixture postgres)
{
    [Fact]
    public async Task Container_accepts_connections()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);

        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT 1", connection);

        (await command.ExecuteScalarAsync(cancellationToken)).ShouldBe(1);
    }
}
