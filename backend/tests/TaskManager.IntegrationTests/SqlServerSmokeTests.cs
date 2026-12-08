using Microsoft.Data.SqlClient;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public class SqlServerSmokeTests(SqlServerContainerFixture sqlServer)
{
    [Fact]
    public async Task Container_accepts_connections()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(sqlServer.ConnectionString);

        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("SELECT 1", connection);

        (await command.ExecuteScalarAsync(cancellationToken)).ShouldBe(1);
    }
}
