using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>HTTPS redirection, HSTS and forwarded headers.</summary>
public class TransportSecurityTests(SqlServerContainerFixture sqlServer)
{
    private const string Hsts = "Strict-Transport-Security";
    private const string Loopback = "127.0.0.1";
    private const string ProxyAddress = "10.0.0.5";
    private const string UntrustedAddress = "198.51.100.7";

    // HSTS is never sent for localhost, so the tests use a public-looking host name.
    private const string HostName = "api.example.com";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task An_http_request_is_redirected_to_https(string environment)
    {
        await using var factory = CreateFactory(environment, ("https_port", "7443"));

        var response = await SendAsync(factory, "http");

        response.StatusCode.ShouldBe(HttpStatusCode.TemporaryRedirect);
        response.Headers.Location.ShouldBe(new Uri($"https://{HostName}:7443/health"));
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Staging", true)]
    [InlineData("Development", false)]
    public async Task Hsts_is_sent_on_https_responses_outside_development(string environment, bool expected)
    {
        await using var factory = CreateFactory(environment);

        var response = await SendAsync(factory, "https");

        response.Headers.Contains(Hsts).ShouldBe(expected);
    }

    [Theory]
    [InlineData(Loopback, null, null)]
    [InlineData(ProxyAddress, "ForwardedHeaders:KnownProxies:0", ProxyAddress)]
    [InlineData(ProxyAddress, "ForwardedHeaders:KnownNetworks:0", "10.0.0.0/8")]
    public async Task The_forwarded_scheme_of_a_trusted_proxy_is_honored(string peer, string? setting, string? value)
    {
        await using var factory = CreateFactory(
            "Production",
            ("https_port", "443"),
            ("FORWARDEDHEADERS_ENABLED", "true"),
            (setting ?? "unused", value));

        var response = await SendAsync(factory, "http", peer, ("X-Forwarded-Proto", "https"));

        // Treated as HTTPS: served rather than redirected, and with HSTS.
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Contains(Hsts).ShouldBeTrue();
    }

    [Theory]
    [InlineData("true", UntrustedAddress)]
    [InlineData("false", Loopback)]
    public async Task The_forwarded_scheme_is_ignored_from_untrusted_peers_and_when_disabled(
        string enabled, string peer)
    {
        await using var factory = CreateFactory(
            "Production", ("https_port", "443"), ("FORWARDEDHEADERS_ENABLED", enabled));

        var response = await SendAsync(factory, "http", peer, ("X-Forwarded-Proto", "https"));

        response.StatusCode.ShouldBe(HttpStatusCode.TemporaryRedirect);
    }

    [Theory]
    [InlineData(ProxyAddress, HttpStatusCode.Accepted)]
    [InlineData(UntrustedAddress, HttpStatusCode.TooManyRequests)]
    public async Task The_rate_limit_uses_the_forwarded_client_ip_only_from_a_trusted_proxy(
        string peer, HttpStatusCode expectedForAnotherClient)
    {
        await using var baseFactory = new ApiFactory(sqlServer.ConnectionString, authPermitLimit: 1);
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder
            .UseSetting("FORWARDEDHEADERS_ENABLED", "true")
            .UseSetting("ForwardedHeaders:KnownProxies:0", ProxyAddress)
            .UseStatedClientIp());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ClientIpStartupFilter.Header, peer);

        var first = await RegisterAsClientAsync(client, "203.0.113.1");
        var anotherClient = await RegisterAsClientAsync(client, "203.0.113.2");

        first.ShouldBe(HttpStatusCode.Accepted);
        anotherClient.ShouldBe(expectedForAnotherClient);
    }

    [Fact]
    public async Task The_forwarded_scheme_of_any_peer_is_honored_when_all_proxies_are_trusted()
    {
        await using var factory = CreateFactory(
            "Production",
            ("https_port", "443"),
            ("FORWARDEDHEADERS_ENABLED", "true"),
            ("ForwardedHeaders:TrustAllProxies", "true"));

        var response = await SendAsync(factory, "http", UntrustedAddress, ("X-Forwarded-Proto", "https"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Contains(Hsts).ShouldBeTrue();
    }

    // The proxy appends the address it saw, so only the last entry cannot be made up by the client.
    [Theory]
    [InlineData("203.0.113.2", HttpStatusCode.Accepted)]
    [InlineData("198.51.100.99, 203.0.113.2", HttpStatusCode.Accepted)]
    [InlineData("198.51.100.99, 203.0.113.1", HttpStatusCode.TooManyRequests)]
    public async Task Behind_a_trusted_platform_proxy_the_rate_limit_uses_the_last_forwarded_entry(
        string nextForwardedFor, HttpStatusCode expected)
    {
        await using var baseFactory = new ApiFactory(sqlServer.ConnectionString, authPermitLimit: 1);
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder
            .UseSetting("FORWARDEDHEADERS_ENABLED", "true")
            .UseSetting("ForwardedHeaders:TrustAllProxies", "true")
            .UseStatedClientIp());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ClientIpStartupFilter.Header, ProxyAddress);

        var first = await RegisterAsClientAsync(client, "198.51.100.7, 203.0.113.1");
        var next = await RegisterAsClientAsync(client, nextForwardedFor);

        first.ShouldBe(HttpStatusCode.Accepted);
        next.ShouldBe(expected);
    }

    private static async Task<HttpStatusCode> RegisterAsClientAsync(HttpClient client, string forwardedFor)
    {
        client.DefaultRequestHeaders.Remove("X-Forwarded-For");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);

        return (await client.RegisterAsync(TestData.UniqueEmail(), "Ana", TestData.Password())).StatusCode;
    }

    private WebApplicationFactory<Program> CreateFactory(
        string environment, params (string Key, string? Value)[] settings) =>
        new ApiFactory(sqlServer.ConnectionString, environment).WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.UseStatedClientIp();
        });

    private static async Task<HttpResponseMessage> SendAsync(
        WebApplicationFactory<Program> factory,
        string scheme,
        string? peer = null,
        params (string Name, string Value)[] headers)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri($"{scheme}://{HostName}"),
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");

        foreach (var (name, value) in peer is null ? headers : [.. headers, (ClientIpStartupFilter.Header, peer)])
        {
            request.Headers.Add(name, value);
        }

        return await client.SendAsync(request, CancellationToken);
    }
}
