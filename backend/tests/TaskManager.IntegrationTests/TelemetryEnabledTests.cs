using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>
/// What the API reports once telemetry is on. The ingestion endpoint is unreachable on purpose, and an in-memory
/// exporter captures what would have been sent.
/// </summary>
public class TelemetryEnabledTests(SqlServerContainerFixture sqlServer) : IAsyncLifetime
{
    private const string UnreachableIngestion =
        "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=http://127.0.0.1:9/";

    private static readonly string[] StatementTags = ["db.statement", "db.query.text"];

    private ApiFactory _factory = null!;

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _factory = new ApiFactory(sqlServer.ConnectionString, telemetryConnectionString: UnreachableIngestion);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task A_request_is_recorded_with_its_route_and_status_and_its_database_call()
    {
        using var client = await SignedInClientAsync();

        var marker = Marker();

        var response = await client.GetAsync($"/api/tasks?{marker}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var server = (await _factory.Telemetry.WaitForActivitiesAsync(activity =>
            activity.Kind == ActivityKind.Server && IsMarked(activity, marker))).ShouldHaveSingleItem();
        Tag(server, "url.path").ShouldBe("/api/tasks");
        Tag(server, "http.route")!.TrimEnd('/').ShouldBe("/api/tasks");
        Tag(server, "http.response.status_code").ShouldBe("200");

        var database = await _factory.Telemetry.WaitForActivitiesAsync(activity =>
            activity.Kind == ActivityKind.Client
            && activity.TraceId == server.TraceId
            && (Tag(activity, "db.system") ?? Tag(activity, "db.system.name")) is not null);
        database.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task A_missing_route_is_recorded_as_404_and_the_response_is_unchanged()
    {
        using var client = _factory.CreateClient();

        var marker = Marker();

        var response = await client.GetAsync($"/api/does-not-exist?{marker}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var server = (await _factory.Telemetry.WaitForActivitiesAsync(activity =>
            activity.Kind == ActivityKind.Server && IsMarked(activity, marker))).ShouldHaveSingleItem();
        Tag(server, "http.response.status_code").ShouldBe("404");
    }

    [Fact]
    public async Task An_unhandled_exception_is_recorded_on_the_request_and_the_problem_response_is_unchanged()
    {
        using var client = _factory.CreateClient();

        var marker = Marker();

        var response = await client.GetAsync($"{TestEndpoints.ThrowRoute}?{marker}", CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.InternalServerError);
        var server = (await _factory.Telemetry.WaitForActivitiesAsync(activity =>
            activity.Kind == ActivityKind.Server && IsMarked(activity, marker))).ShouldHaveSingleItem();
        Tag(server, "http.response.status_code").ShouldBe("500");
        server.Status.ShouldBe(ActivityStatusCode.Error);
        // The exception reaches Application Insights as a log record that carries it and the request's trace id.
        var logged = await _factory.Telemetry.WaitForLogRecordsAsync(record =>
            record.Exception is InvalidOperationException && record.TraceId == server.TraceId);
        logged.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task A_log_message_at_information_is_exported()
    {
        var message = $"telemetry-check-{Guid.NewGuid():N}";

        _factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Telemetry.Tests")
            .LogInformation("{Marker}", message);

        var records = await _factory.Telemetry.WaitForLogRecordsAsync(record =>
            record.Attributes?.Any(attribute => message.Equals(attribute.Value as string, StringComparison.Ordinal))
            == true);
        records.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task A_health_request_is_not_recorded()
    {
        using var client = _factory.CreateClient();
        var (healthMarker, laterMarker) = (Marker(), Marker());

        var response = await client.GetAsync($"/health?{healthMarker}", CancellationToken);
        // A later request that is recorded, so that "nothing yet" cannot be mistaken for "not exported yet".
        (await client.GetAsync($"/api/does-not-exist?{laterMarker}", CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await _factory.Telemetry.WaitForActivitiesAsync(activity => IsMarked(activity, laterMarker));
        _factory.Telemetry.AllActivities().ShouldNotContain(activity => IsMarked(activity, healthMarker));
    }

    [Fact]
    public async Task Database_calls_carry_no_statement_text()
    {
        using var client = await SignedInClientAsync();
        (await client.GetAsync("/api/tasks", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var database = await _factory.Telemetry.WaitForActivitiesAsync(activity =>
            activity.Kind == ActivityKind.Client
            && (Tag(activity, "db.system") ?? Tag(activity, "db.system.name")) is not null);

        database.ShouldNotBeEmpty();
        foreach (var activity in database)
        {
            foreach (var tag in StatementTags)
            {
                activity.GetTagItem(tag).ShouldBeNull();
            }
        }
    }

    private async Task<HttpClient> SignedInClientAsync()
    {
        using var anonymous = _factory.CreateClient();
        var (email, password) = (TestData.UniqueEmail(), TestData.Password());
        (await anonymous.RegisterAsync(email, TestData.DisplayName(), password)).EnsureSuccessStatusCode();
        var login = await anonymous.LoginAsync(email, password);
        var body = await login.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    // The activity sources are process-wide, so a host also sees the requests of tests running in parallel.
    private static string Marker() => $"probe={Guid.NewGuid():N}";

    private static bool IsMarked(Activity activity, string marker) =>
        Tag(activity, "url.query")?.Contains(marker, StringComparison.Ordinal) == true;

    private static string? Tag(Activity activity, string name) => activity.GetTagItem(name)?.ToString();
}
