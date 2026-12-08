using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application.Abstractions.Data;
using TaskManager.Infrastructure;
using TaskManager.Infrastructure.Persistence;

namespace TaskManager.UnitTests.Infrastructure;

public class DependencyInjectionTests
{
    private const string ConnectionString = "Server=db.example.test;Database=sample;User Id=someone";

    [Fact]
    public async Task AddInfrastructure_resolves_the_db_context_and_connection_factory()
    {
        await using var provider = BuildProvider(ConnectionString);
        await using var scope = provider.CreateAsyncScope();

        scope.ServiceProvider.GetService<AppDbContext>().ShouldNotBeNull();
        scope.ServiceProvider.GetService<IDbConnectionFactory>().ShouldNotBeNull();
    }

    [Fact]
    public async Task Db_context_and_connection_factory_use_the_configured_connection_string()
    {
        await using var provider = BuildProvider(ConnectionString);
        await using var scope = provider.CreateAsyncScope();

        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var factory = provider.GetRequiredService<IDbConnectionFactory>().ShouldBeOfType<SqlConnectionFactory>();
        await using var connection = factory.CreateConnection();

        foreach (var connectionString in new[]
                 {
                     context.Database.GetDbConnection().ConnectionString, connection.ConnectionString,
                 })
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            (builder.DataSource, builder.InitialCatalog, builder.UserID)
                .ShouldBe(("db.example.test", "sample", "someone"));
        }
    }

    [Fact]
    public async Task Missing_connection_string_fails_with_a_clear_message()
    {
        await using var provider = BuildProvider(connectionString: null);
        await using var scope = provider.CreateAsyncScope();

        var fromContext = Should.Throw<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<AppDbContext>());
        var fromFactory = Should.Throw<InvalidOperationException>(
            () => provider.GetRequiredService<IDbConnectionFactory>());

        fromContext.Message.ShouldContain("ConnectionStrings:Default");
        fromFactory.Message.ShouldContain("ConnectionStrings:Default");
    }

    [Fact]
    public async Task Db_context_retries_writes_on_transient_errors()
    {
        await using var provider = BuildProvider(ConnectionString);
        await using var scope = provider.CreateAsyncScope();

        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        context.Database.CreateExecutionStrategy().RetriesOnFailure.ShouldBeTrue();
    }

    // The API in Azure signs in with its managed identity, and the migrations of a deployment with the Azure
    // CLI sign-in. A missing provider would show only when a connection is opened.
    [Theory]
    [InlineData("Active Directory Managed Identity", SqlAuthenticationMethod.ActiveDirectoryManagedIdentity)]
    [InlineData("Active Directory Default", SqlAuthenticationMethod.ActiveDirectoryDefault)]
    public async Task Entra_authentication_is_available_to_the_db_context_and_connection_factory(
        string authentication, SqlAuthenticationMethod method)
    {
        await using var provider = BuildProvider(
            $"Server=db.example.test;Database=sample;Authentication={authentication};Encrypt=True");
        await using var scope = provider.CreateAsyncScope();

        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.GetDbConnection().ShouldBeOfType<SqlConnection>();
        var factory = provider.GetRequiredService<IDbConnectionFactory>().ShouldBeOfType<SqlConnectionFactory>();
        await using var connection = factory.CreateConnection();

        SqlAuthenticationProvider.GetProvider(method).ShouldNotBeNull();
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
