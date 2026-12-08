using System.Net;
using System.Text.Json;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>Covers the scenarios of the service-health specification.</summary>
public class ServiceHealthTests(SqlServerContainerFixture sqlServer)
{
    private const string Host = "127.0.0.1";
    private const string User = "health_probe_user";
    private const string Password = "health_probe_password";

    // Nothing listens on port 1, so the database is unreachable without stopping the shared container.
    private const string UnreachableConnectionString =
        $"Server=tcp:{Host},1;Database=health_probe_database;User Id={User};Password={Password};" +
        "Connect Timeout=3;TrustServerCertificate=True";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reachable_database_returns_200_healthy()
    {
        var (response, body) = await GetHealthAsync(sqlServer.ConnectionString);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertStatuses(body, "Healthy");
    }

    [Fact]
    public async Task Request_without_credentials_is_not_rejected()
    {
        var (response, _) = await GetHealthAsync(sqlServer.ConnectionString);

        response.RequestMessage!.Headers.Authorization.ShouldBeNull();
        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Unreachable_database_returns_503_unhealthy()
    {
        var (response, body) = await GetHealthAsync(UnreachableConnectionString);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        AssertStatuses(body, "Unhealthy");
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Unhealthy_report_leaks_no_sensitive_details(string environment)
    {
        var (_, body) = await GetHealthAsync(UnreachableConnectionString, environment);

        foreach (var secret in new[]
                 {
                     Host, User, Password, "health_probe_database", "Server=", "Exception", "SqlClient", "   at ",
                 })
        {
            body.ShouldNotContain(secret, Case.Insensitive);
        }
    }

    private static void AssertStatuses(string body, string expected)
    {
        using var json = JsonDocument.Parse(body);
        json.RootElement.GetProperty("status").GetString().ShouldBe(expected);
        json.RootElement.GetProperty("entries").GetProperty("database").GetProperty("status").GetString()
            .ShouldBe(expected);
    }

    private static async Task<(HttpResponseMessage Response, string Body)> GetHealthAsync(
        string connectionString,
        string environment = "Development")
    {
        await using var factory = new ApiFactory(connectionString, environment);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", CancellationToken);

        return (response, await response.Content.ReadAsStringAsync(CancellationToken));
    }
}
