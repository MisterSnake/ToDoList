using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TaskManager.Application.Abstractions.Security;
using TaskManager.Infrastructure.Security;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public class RateLimitingTests(SqlServerContainerFixture sqlServer)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_request_over_the_limit_gets_429_problem_details_with_retry_after()
    {
        await using var factory = CreateFactory(out _);
        using var client = ClientFrom(factory, "203.0.113.1");
        await ExhaustLimitAsync(client);

        var response = await client.LoginAsync(TestData.UniqueEmail(), TestData.Password());

        await response.ReadProblemAsync(HttpStatusCode.TooManyRequests);
        var retryAfter = response.Headers.RetryAfter.ShouldNotBeNull().Delta.ShouldNotBeNull();
        retryAfter.ShouldBeInRange(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
    }

    [Fact]
    public async Task A_rejected_request_hashes_no_password_and_creates_no_account()
    {
        await using var factory = CreateFactory(out var hasher);
        using var client = ClientFrom(factory, "203.0.113.1");
        await ExhaustLimitAsync(client);
        var operationsBefore = hasher.Operations.Count;
        var email = TestData.UniqueEmail();
        var password = TestData.Password();

        var register = await client.RegisterAsync(email, "Ana", password);
        var login = await client.LoginAsync(email, password);

        register.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        login.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        hasher.Operations.Count.ShouldBe(operationsBefore);
        (await AuthApi.StoredUsersAsync(sqlServer.ConnectionString, email)).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_limit_covers_every_auth_endpoint_together()
    {
        await using var factory = CreateFactory(out _);
        using var client = ClientFrom(factory, "203.0.113.1");
        await client.RegisterAsync(TestData.UniqueEmail(), "Ana", TestData.Password());
        await client.GetAsync(AuthApi.MeRoute, CancellationToken);

        var response = await client.LoginAsync(TestData.UniqueEmail(), TestData.Password());

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Another_client_ip_is_not_affected()
    {
        await using var factory = CreateFactory(out _);
        using var first = ClientFrom(factory, "203.0.113.1");
        using var second = ClientFrom(factory, "203.0.113.2");
        await ExhaustLimitAsync(first);

        var blocked = await first.RegisterAsync(TestData.UniqueEmail(), "Ana", TestData.Password());
        var other = await second.RegisterAsync(TestData.UniqueEmail(), "Ana", TestData.Password());

        blocked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        other.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Endpoints_outside_the_auth_group_are_not_limited()
    {
        await using var factory = CreateFactory(out _);
        using var client = ClientFrom(factory, "203.0.113.1");
        await ExhaustLimitAsync(client);

        var health = await client.GetAsync("/health", CancellationToken);
        var other = await client.PostAsJsonAsync(
            TestEndpoints.ValidatedRoute, new TestCommand("name", 1), CancellationToken);

        health.StatusCode.ShouldBe(HttpStatusCode.OK);
        other.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    /// <summary>Uses up the two requests the factory allows per window.</summary>
    private static async Task ExhaustLimitAsync(HttpClient client)
    {
        for (var request = 0; request < 2; request++)
        {
            (await client.RegisterAsync(TestData.UniqueEmail(), "Ana", TestData.Password()))
                .StatusCode.ShouldBe(HttpStatusCode.Accepted);
        }
    }

    private WebApplicationFactory<Program> CreateFactory(out RecordingPasswordHasher hasher)
    {
        var recording = hasher = new RecordingPasswordHasher();

        return new ApiFactory(sqlServer.ConnectionString, authPermitLimit: 2)
            .WithWebHostBuilder(builder => builder.UseStatedClientIp().ConfigureTestServices(services =>
                services.AddSingleton<IPasswordHasher>(provider =>
                {
                    recording.Inner = new Argon2idPasswordHasher(
                        provider.GetRequiredService<IOptions<PasswordHashingOptions>>());
                    return recording;
                })));
    }

    private static HttpClient ClientFrom(WebApplicationFactory<Program> factory, string ipAddress)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ClientIpStartupFilter.Header, ipAddress);
        return client;
    }

    private sealed class RecordingPasswordHasher : IPasswordHasher
    {
        public IPasswordHasher Inner { get; set; } = null!;

        public ConcurrentQueue<string> Operations { get; } = new();

        public string DummyHash => Inner.DummyHash;

        public string Hash(string password)
        {
            Operations.Enqueue(nameof(Hash));
            return Inner.Hash(password);
        }

        public bool Verify(string password, string hash)
        {
            Operations.Enqueue(nameof(Verify));
            return Inner.Verify(password, hash);
        }
    }
}
