using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.SqlClient;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>Covers the login, current-user and default-authentication scenarios of user-authentication.</summary>
public sealed class LoginEndpointTests : IAsyncLifetime
{
    private readonly string _connectionString;
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    private readonly string _email = TestData.UniqueEmail();
    private readonly string _displayName = TestData.DisplayName();
    private readonly string _password = TestData.Password();

    public LoginEndpointTests(SqlServerContainerFixture sqlServer)
    {
        _connectionString = sqlServer.ConnectionString;
        _factory = new ApiFactory(_connectionString);
        _client = _factory.CreateClient();
    }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() =>
        (await _client.RegisterAsync(_email, _displayName, _password)).EnsureSuccessStatusCode();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Correct_credentials_return_a_token_its_expiry_and_the_user(bool differentCaseAndSpaces)
    {
        var typed = differentCaseAndSpaces ? $" {_email.ToUpperInvariant()} " : _email;
        var before = DateTimeOffset.UtcNow;

        var response = await _client.LoginAsync(typed, _password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await ReadJsonAsync(response);
        body.GetProperty("accessToken").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("expiresAt").GetDateTimeOffset()
            .ShouldBeInRange(before.AddMinutes(59), DateTimeOffset.UtcNow.AddMinutes(60));
        var user = body.GetProperty("user");
        user.EnumerateObject().Select(property => property.Name).ShouldBe(["id", "displayName"]);
        user.GetProperty("id").GetGuid().ShouldBe(await StoredIdAsync());
        user.GetProperty("displayName").GetString().ShouldBe(_displayName);
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_email_get_the_same_401()
    {
        var wrongPassword = await _client.LoginAsync(_email, TestData.Password());
        var unknownEmail = await _client.LoginAsync(TestData.UniqueEmail(), _password);

        var first = await wrongPassword.ReadProblemAsync(HttpStatusCode.Unauthorized);
        var second = await unknownEmail.ReadProblemAsync(HttpStatusCode.Unauthorized);
        first.GetProperty("title").GetString().ShouldBe("Invalid email or password");
        WithoutTraceId(second).ShouldBe(WithoutTraceId(first));
    }

    [Fact]
    public async Task Empty_fields_return_400_with_an_entry_for_each_one()
    {
        var response = await _client.LoginAsync("", "");

        var problem = await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        problem.ErrorFields().ShouldBe(["email", "password"], ignoreOrder: true);
    }

    [Fact]
    public async Task An_oversized_password_returns_400()
    {
        var response = await _client.LoginAsync(_email, new string('a', 129));

        (await response.ReadProblemAsync(HttpStatusCode.BadRequest)).ErrorFields().ShouldBe(["password"]);
    }

    [Fact]
    public async Task A_login_body_over_4_KB_returns_413()
    {
        var response = await _client.LoginAsync(_email, new string('a', 4096));

        await response.ReadProblemAsync(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task Me_with_the_issued_token_returns_the_same_user()
    {
        var login = await ReadJsonAsync(await _client.LoginAsync(_email, _password));

        var response = await GetMeAsync(login.GetProperty("accessToken").GetString());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadJsonAsync(response)).GetRawText().ShouldBe(login.GetProperty("user").GetRawText());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-token")]
    public async Task Me_without_a_readable_token_returns_401(string? token)
    {
        var response = await GetMeAsync(token);

        await response.ReadProblemAsync(HttpStatusCode.Unauthorized);
    }

    // A minute past its expiry, which is beyond the 30 seconds of clock skew that are tolerated.
    [Fact]
    public async Task Me_with_an_expired_token_returns_401()
    {
        await using var pastFactory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<TimeProvider>(new ShiftedTimeProvider(TimeSpan.FromMinutes(-61)))));
        using var pastClient = pastFactory.CreateClient();
        var login = await ReadJsonAsync(await pastClient.LoginAsync(_email, _password));

        var response = await GetMeAsync(login.GetProperty("accessToken").GetString());

        await response.ReadProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_with_a_tampered_signature_returns_401()
    {
        var login = await ReadJsonAsync(await _client.LoginAsync(_email, _password));
        var token = login.GetProperty("accessToken").GetString()!.ToCharArray();
        // Not the last character, some of whose bits are padding that changing it may leave alone.
        var index = token.Length - 10;
        token[index] = token[index] == 'A' ? 'B' : 'A';

        var response = await GetMeAsync(new string(token));

        await response.ReadProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_returns_401_when_the_account_no_longer_exists()
    {
        var login = await ReadJsonAsync(await _client.LoginAsync(_email, _password));
        await using (var connection = new SqlConnection(_connectionString))
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM users WHERE normalized_email = @_email",
                new { _email },
                cancellationToken: CancellationToken));
        }

        var response = await GetMeAsync(login.GetProperty("accessToken").GetString());

        await response.ReadProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_endpoint_that_does_not_opt_out_requires_authentication()
    {
        var anonymous = await _client.GetAsync(TestEndpoints.ProtectedRoute, CancellationToken);
        var login = await ReadJsonAsync(await _client.LoginAsync(_email, _password));
        var authenticated = await GetAsync(
            TestEndpoints.ProtectedRoute, login.GetProperty("accessToken").GetString());

        await anonymous.ReadProblemAsync(HttpStatusCode.Unauthorized);
        authenticated.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Health_and_the_test_endpoints_stay_anonymous()
    {
        var health = await _client.GetAsync("/health", CancellationToken);
        var testEndpoint = await _client.PostAsJsonAsync(
            TestEndpoints.ValidatedRoute, new TestCommand("name", 1), CancellationToken);

        health.StatusCode.ShouldBe(HttpStatusCode.OK);
        testEndpoint.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private Task<HttpResponseMessage> GetMeAsync(string? token) => GetAsync(AuthApi.MeRoute, token);

    private async Task<HttpResponseMessage> GetAsync(string route, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, route);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await _client.SendAsync(request, CancellationToken);
    }

    private async Task<Guid> StoredIdAsync() =>
        (await AuthApi.StoredUsersAsync(_connectionString, _email)).ShouldHaveSingleItem().Id;

    private static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);

    private static string[] WithoutTraceId(JsonElement problem) =>
        problem.EnumerateObject()
            .Where(property => property.Name != "traceId")
            .Select(property => $"{property.Name}={property.Value.GetRawText()}")
            .ToArray();

    private sealed class ShiftedTimeProvider(TimeSpan shift) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + shift;
    }
}
