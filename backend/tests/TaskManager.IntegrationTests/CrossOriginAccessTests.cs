using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>Which browser origins may call the API.</summary>
public class CrossOriginAccessTests(SqlServerContainerFixture sqlServer)
{
    private const string AllowedOrigin = "https://app.example.net";
    private const string UnknownOrigin = "https://evil.example.org";
    private const string AllowOrigin = "Access-Control-Allow-Origin";
    private const string TasksRoute = "/api/tasks";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_allowed_origin_may_read_the_response()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await SendAsync(client, HttpMethod.Get, "/health", AllowedOrigin);

        Header(response, AllowOrigin).ShouldBe(AllowedOrigin);
    }

    [Theory]
    [InlineData(UnknownOrigin)]
    [InlineData("http://app.example.net")]
    [InlineData("https://app.example.net:8443")]
    public async Task Any_other_origin_may_not_read_the_response(string origin)
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await SendAsync(client, HttpMethod.Get, "/health", origin);

        Header(response, AllowOrigin).ShouldBeNull();
    }

    [Fact]
    public async Task No_origin_is_allowed_when_none_is_configured()
    {
        await using var factory = new ApiFactory(sqlServer.ConnectionString);
        using var client = factory.CreateClient();

        var response = await SendAsync(client, HttpMethod.Get, "/health", AllowedOrigin);
        var preflight = await PreflightAsync(client, TasksRoute, AllowedOrigin);

        Header(response, AllowOrigin).ShouldBeNull();
        Header(preflight, AllowOrigin).ShouldBeNull();
    }

    [Fact]
    public async Task A_preflight_for_a_protected_endpoint_is_answered_without_a_token()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await PreflightAsync(client, TasksRoute, AllowedOrigin);

        response.IsSuccessStatusCode.ShouldBeTrue();
        Header(response, AllowOrigin).ShouldBe(AllowedOrigin);
        Header(response, "Access-Control-Allow-Methods").ShouldNotBeNull().ShouldContain("POST");
        var headers = Header(response, "Access-Control-Allow-Headers").ShouldNotBeNull();
        headers.ShouldContain("Authorization");
        headers.ShouldContain("Content-Type");
        Header(response, "Access-Control-Allow-Credentials").ShouldBeNull();
    }

    [Fact]
    public async Task A_preflight_from_an_unknown_origin_is_not_allowed()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await PreflightAsync(client, TasksRoute, UnknownOrigin);

        Header(response, AllowOrigin).ShouldBeNull();
    }

    [Fact]
    public async Task Preflights_do_not_use_up_the_auth_rate_limit()
    {
        await using var factory = CreateFactory(authPermitLimit: 1);
        using var client = factory.CreateClient();

        for (var request = 0; request < 3; request++)
        {
            var response = await PreflightAsync(client, AuthApi.LoginRoute, AllowedOrigin);

            response.IsSuccessStatusCode.ShouldBeTrue();
            Header(response, AllowOrigin).ShouldBe(AllowedOrigin);
        }
    }

    [Theory]
    [InlineData(TasksRoute, HttpStatusCode.Unauthorized)]
    [InlineData("/does-not-exist", HttpStatusCode.NotFound)]
    [InlineData(TestEndpoints.ThrowRoute, HttpStatusCode.InternalServerError)]
    public async Task Error_responses_can_be_read_by_the_allowed_origin(string route, HttpStatusCode status)
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await SendAsync(client, HttpMethod.Get, route, AllowedOrigin);

        // An unknown route requires authentication too, so only a signed-in caller learns that it does not exist.
        if (status == HttpStatusCode.NotFound)
        {
            response = await SendSignedInAsync(client, route);
        }

        await response.ReadProblemAsync(status);
        Header(response, AllowOrigin).ShouldBe(AllowedOrigin);
    }

    [Fact]
    public async Task A_rate_limited_response_can_be_read_and_exposes_retry_after()
    {
        await using var factory = CreateFactory(authPermitLimit: 1);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Origin", AllowedOrigin);
        await client.LoginAsync(TestData.UniqueEmail(), TestData.Password());

        var response = await client.LoginAsync(TestData.UniqueEmail(), TestData.Password());

        await response.ReadProblemAsync(HttpStatusCode.TooManyRequests);
        Header(response, AllowOrigin).ShouldBe(AllowedOrigin);
        Header(response, "Access-Control-Expose-Headers").ShouldBe("Retry-After");
    }

    private WebApplicationFactory<Program> CreateFactory(int authPermitLimit = 100) =>
        new ApiFactory(sqlServer.ConnectionString, authPermitLimit: authPermitLimit)
            .WithWebHostBuilder(builder => builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin));

    private static async Task<HttpResponseMessage> SendSignedInAsync(HttpClient client, string route)
    {
        var (email, password) = (TestData.UniqueEmail(), TestData.Password());
        (await client.RegisterAsync(email, TestData.DisplayName(), password)).EnsureSuccessStatusCode();
        var login = await (await client.LoginAsync(email, password))
            .Content.ReadFromJsonAsync<JsonElement>(CancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Get, route);
        request.Headers.Add("Origin", AllowedOrigin);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", login.GetProperty("accessToken").GetString());
        return await client.SendAsync(request, CancellationToken);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string route, string origin)
    {
        using var request = new HttpRequestMessage(method, route);
        request.Headers.Add("Origin", origin);
        return await client.SendAsync(request, CancellationToken);
    }

    private static async Task<HttpResponseMessage> PreflightAsync(HttpClient client, string route, string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, route);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization, content-type");
        return await client.SendAsync(request, CancellationToken);
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : null;
}
