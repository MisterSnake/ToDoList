using Microsoft.EntityFrameworkCore;
using TaskManager.Infrastructure.Persistence;
using TaskManager.IntegrationTests.Infrastructure;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(PostgresContainerFixture))]

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>
/// Starts one PostgreSQL container that is shared by every integration test in the run, and builds its schema
/// with the real EF Core migration chain.
/// </summary>
/// <remarks>
/// Data isolation: tests do not clean up, reset or roll back. Each test writes only data that cannot collide
/// with anything else (see <see cref="TestData"/>: generated emails with a GUID suffix) and asserts only on its own
/// rows, so tests can run in parallel and against a database that already holds data. Never assert on a whole table,
/// such as its row count. A tool such as Respawn can be added once a feature needs empty tables.
/// </remarks>
public sealed class PostgresContainerFixture : IAsyncLifetime
{
    /// <summary>Must match the image used in docker-compose.yml.</summary>
    private const string Image = "postgres:19-alpine";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(Image).Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options;
        await using var context = new AppDbContext(options);
        await context.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
