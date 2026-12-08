using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TaskManager.Infrastructure.Persistence;
using TaskManager.IntegrationTests.Infrastructure;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(SqlServerContainerFixture))]

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>
/// Starts one SQL Server container that is shared by every integration test in the run, and builds its schema
/// with the real EF Core migration chain.
/// </summary>
/// <remarks>
/// Data isolation: tests do not clean up, reset or roll back. Each test writes only data that cannot collide
/// with anything else (see <see cref="TestData"/>: generated emails with a GUID suffix) and asserts only on its own
/// rows, so tests can run in parallel and against a database that already holds data. Never assert on a whole table,
/// such as its row count. A tool such as Respawn can be added once a feature needs empty tables.
/// </remarks>
public sealed class SqlServerContainerFixture : IAsyncLifetime
{
    /// <summary>Must match the image used in docker-compose.yml.</summary>
    private const string Image = "mcr.microsoft.com/mssql/server:2025-latest";

    private readonly MsSqlContainer _container = new MsSqlBuilder(Image).Build();

    /// <summary>The application's own database, which the migrations create, rather than <c>master</c>.</summary>
    public string ConnectionString =>
        new SqlConnectionStringBuilder(_container.GetConnectionString()) { InitialCatalog = "taskmanager" }
            .ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options;
        await using var context = new AppDbContext(options);
        await context.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
