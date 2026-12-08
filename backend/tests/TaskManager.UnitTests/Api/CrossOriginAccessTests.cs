using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TaskManager.Api.Cors;

namespace TaskManager.UnitTests.Api;

public class CrossOriginAccessTests
{
    [Fact]
    public void The_policy_allows_exactly_the_configured_origins()
    {
        var policy = BuildPolicy("https://app.example.net", "https://other.example.net:8443");

        policy.Origins.ShouldBe(["https://app.example.net", "https://other.example.net:8443"]);
        policy.AllowAnyOrigin.ShouldBeFalse();
    }

    [Fact]
    public void The_policy_allows_the_methods_and_headers_of_the_api_and_no_credentials()
    {
        var policy = BuildPolicy("https://app.example.net");

        policy.Methods.ShouldBe(["GET", "POST", "PUT", "DELETE"]);
        policy.Headers.ShouldBe(["Authorization", "Content-Type"]);
        policy.ExposedHeaders.ShouldBe(["Retry-After"]);
        policy.SupportsCredentials.ShouldBeFalse();
    }

    [Fact]
    public void No_origin_is_allowed_when_none_is_configured()
    {
        var policy = BuildPolicy();

        policy.Origins.ShouldBeEmpty();
        policy.AllowAnyOrigin.ShouldBeFalse();
    }

    [Fact]
    public void A_wildcard_origin_is_refused()
    {
        var exception = Should.Throw<InvalidOperationException>(() => BuildPolicy("*"));

        exception.Message.ShouldContain("Cors:AllowedOrigins");
    }

    private static CorsPolicy BuildPolicy(params string[] origins)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(origins.Select((origin, index) =>
                new KeyValuePair<string, string?>($"Cors:AllowedOrigins:{index}", origin)))
            .Build();
        using var provider = new ServiceCollection().AddCrossOriginAccess(configuration).BuildServiceProvider();

        return provider.GetRequiredService<IOptions<CorsOptions>>().Value
            .GetPolicy(CrossOriginAccess.PolicyName)
            .ShouldNotBeNull();
    }
}
