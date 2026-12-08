using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TaskManager.Application.Abstractions.Data;
using TaskManager.Infrastructure;
using TaskManager.Infrastructure.Persistence;

namespace TaskManager.UnitTests.Infrastructure;

public class DependencyInjectionTests
{
    private const string ConnectionString = "Host=db.example.test;Database=sample;Username=someone";

    [Fact]
    public async Task AddInfrastructure_resolves_the_db_context_and_connection_factory()
    {
        await using var provider = BuildProvider(ConnectionString);
        await using var scope = provider.CreateAsyncScope();

        scope.ServiceProvider.GetService<AppDbContext>().ShouldNotBeNull();
        scope.ServiceProvider.GetService<IDbConnectionFactory>().ShouldNotBeNull();
    }

    [Fact]
    public async Task Db_context_uses_the_shared_data_source_built_from_configuration()
    {
        await using var provider = BuildProvider(ConnectionString);
        await using var scope = provider.CreateAsyncScope();

        var dataSource = provider.GetRequiredService<NpgsqlDataSource>();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        new NpgsqlConnectionStringBuilder(dataSource.ConnectionString).Host.ShouldBe("db.example.test");
        context.Database.GetDbConnection().ConnectionString.ShouldBe(dataSource.ConnectionString);
    }

    [Fact]
    public async Task Missing_connection_string_fails_with_a_clear_message()
    {
        await using var provider = BuildProvider(connectionString: null);

        var exception = Should.Throw<InvalidOperationException>(() => provider.GetRequiredService<NpgsqlDataSource>());

        exception.Message.ShouldContain("ConnectionStrings:Default");
    }

    private static ServiceProvider BuildProvider(string? connectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = connectionString })
            .Build();

        return new ServiceCollection()
            .AddInfrastructure(configuration)
            .BuildServiceProvider(validateScopes: true);
    }
}
