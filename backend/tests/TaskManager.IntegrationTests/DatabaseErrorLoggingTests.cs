using System.Net;
using Dapper;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Data.SqlClient;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>An expected duplicate must not look like a failure in the log, and a real failure still must.</summary>
public class DatabaseErrorLoggingTests(SqlServerContainerFixture sqlServer)
{
    // The SQL Server error for a table that does not exist.
    private const int InvalidObjectName = 208;

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Registering_an_existing_email_logs_no_error()
    {
        var logs = new RecordingLoggerProvider();
        await using var baseFactory = new ApiFactory(sqlServer.ConnectionString);
        await using var factory = WithLogs(baseFactory, logs);
        using var client = factory.CreateClient();
        var email = TestData.UniqueEmail();

        await client.RegisterAsync(email, "Ana", TestData.Password());
        var duplicate = await client.RegisterAsync(email, "Ana", TestData.Password());

        duplicate.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        logs.Entries.ShouldContain(entry => entry.Message.Contains("existing account"));
        Errors(logs).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_failed_write_that_is_not_a_duplicate_is_still_logged_as_an_error()
    {
        // A database without the schema, so that the insert fails for a real reason.
        var name = $"logging_{Guid.NewGuid():N}";
        await using (var connection = new SqlConnection(sqlServer.ConnectionString))
        {
            await connection.ExecuteAsync(new CommandDefinition(
                $"CREATE DATABASE {name}", cancellationToken: CancellationToken));
        }

        var logs = new RecordingLoggerProvider();
        await using var baseFactory = new ApiFactory(
            new SqlConnectionStringBuilder(sqlServer.ConnectionString) { InitialCatalog = name }.ConnectionString);
        await using var factory = WithLogs(baseFactory, logs);
        using var client = factory.CreateClient();

        var response = await client.RegisterAsync(TestData.UniqueEmail(), "Ana", TestData.Password());

        await response.ReadProblemAsync(HttpStatusCode.InternalServerError);
        Errors(logs).ShouldContain(entry =>
            ErrorNumber(entry.Exception) == InvalidObjectName);
    }

    private static int? ErrorNumber(Exception? exception) =>
        exception?.GetBaseException() is SqlException error ? error.Number : null;

    private static RecordingLoggerProvider.LogEntry[] Errors(RecordingLoggerProvider logs) =>
        logs.Entries.Where(entry => entry.Level >= LogLevel.Error).ToArray();

    private static WebApplicationFactory<Program> WithLogs(
        WebApplicationFactory<Program> factory, RecordingLoggerProvider logs) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<ILoggerProvider>(logs)));
}
