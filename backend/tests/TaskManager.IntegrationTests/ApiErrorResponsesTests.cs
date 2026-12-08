using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>Covers the scenarios of the api-error-responses specification.</summary>
public class ApiErrorResponsesTests(SqlServerContainerFixture sqlServer)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Single_invalid_field_returns_400_with_that_field_and_is_not_processed()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            TestEndpoints.ValidatedRoute, new TestCommand("", 1), CancellationToken);

        var errors = (await ReadProblemAsync(response, HttpStatusCode.BadRequest)).GetProperty("errors");
        errors.EnumerateObject().Select(field => field.Name).ShouldBe(["name"]);
        errors.GetProperty("name").GetArrayLength().ShouldBeGreaterThan(0);
        factory.Recorder.Handled.ShouldBeEmpty();
    }

    [Fact]
    public async Task Several_invalid_fields_return_400_with_an_entry_for_each_one()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            TestEndpoints.ValidatedRoute, new TestCommand(null, 0), CancellationToken);

        var errors = (await ReadProblemAsync(response, HttpStatusCode.BadRequest)).GetProperty("errors");
        errors.EnumerateObject().Select(field => field.Name).ShouldBe(["name", "quantity"], ignoreOrder: true);
        factory.Recorder.Handled.ShouldBeEmpty();
    }

    // Minimal APIs report an unreadable body by throwing in Development and by status code elsewhere,
    // so both paths are covered.
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Invalid_json_body_returns_400(string environment)
    {
        await using var factory = CreateFactory(environment);
        using var client = factory.CreateClient();
        using var content = new StringContent("{ not json", Encoding.UTF8, "application/json");

        var response = await client.PostAsync(TestEndpoints.JsonRoute, content, CancellationToken);

        await ReadProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Unknown_route_returns_404()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/does-not-exist", CancellationToken);

        await ReadProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Unsupported_method_returns_405_as_problem_details()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.DeleteAsync(TestEndpoints.ThrowRoute, CancellationToken);

        await ReadProblemAsync(response, HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task Errors_are_problem_details_even_when_the_client_does_not_accept_json()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html");

        var response = await client.GetAsync("/does-not-exist", CancellationToken);

        await ReadProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Unhandled_exception_returns_500_without_internal_details_outside_development(string environment)
    {
        await using var factory = CreateFactory(environment);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(TestEndpoints.ThrowRoute, CancellationToken);

        var problem = await ReadProblemAsync(response, HttpStatusCode.InternalServerError);
        problem.GetProperty("title").GetString().ShouldBe("An unexpected error occurred.");
        var body = problem.GetRawText();
        body.ShouldNotContain(TestEndpoints.ExceptionMessage);
        body.ShouldNotContain(nameof(InvalidOperationException));
        body.ShouldNotContain(nameof(TestEndpoints));
        problem.TryGetProperty("detail", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Unhandled_exception_is_logged_with_the_trace_id_returned_to_the_client()
    {
        var logs = new RecordingLoggerProvider();
        await using var baseFactory = CreateFactory("Production");
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<ILoggerProvider>(logs)));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(TestEndpoints.ThrowRoute, CancellationToken);

        var problem = await ReadProblemAsync(response, HttpStatusCode.InternalServerError);
        var traceId = problem.GetProperty("traceId").GetString()!;
        logs.Entries.ShouldContain(entry =>
            entry.Level == LogLevel.Error &&
            entry.Exception != null &&
            entry.Exception.Message == TestEndpoints.ExceptionMessage &&
            entry.Message.Contains(traceId));
    }

    private ApiFactory CreateFactory(string environment = "Development") =>
        new(sqlServer.ConnectionString, environment);

    /// <summary>Asserts the shape every error response must have and returns its body.</summary>
    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        body.GetProperty("type").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("status").GetInt32().ShouldBe((int)expected);
        body.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        return body;
    }
}
