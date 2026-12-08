using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TaskManager.Api.Transport;
using IPNetwork = System.Net.IPNetwork;

namespace TaskManager.UnitTests.Api;

public class TrustedProxiesTests
{
    private const string TrustAll = "ForwardedHeaders:TrustAllProxies";
    private const string KnownProxy = "ForwardedHeaders:KnownProxies:0";

    [Fact]
    public void Trusting_all_proxies_accepts_any_peer_but_reads_only_the_last_forwarded_entry()
    {
        var options = BuildOptions((TrustAll, "true"), (KnownProxy, "10.0.0.5"));

        options.KnownProxies.ShouldBeEmpty();
        options.KnownIPNetworks.ShouldBeEmpty();
        options.ForwardLimit.ShouldBe(1);
        options.ForwardedHeaders.ShouldBe(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public void Only_loopback_is_trusted_by_default(string? trustAll)
    {
        var options = BuildOptions((TrustAll, trustAll));

        options.KnownProxies.ShouldBe([IPAddress.IPv6Loopback]);
        options.KnownIPNetworks.ShouldBe([IPNetwork.Parse("127.0.0.0/8")]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public void Configured_proxies_and_networks_replace_loopback(string? trustAll)
    {
        var options = BuildOptions(
            (TrustAll, trustAll),
            (KnownProxy, "10.0.0.5"),
            ("ForwardedHeaders:KnownNetworks:0", "10.1.0.0/16"));

        options.KnownProxies.ShouldBe([IPAddress.Parse("10.0.0.5")]);
        options.KnownIPNetworks.ShouldBe([IPNetwork.Parse("10.1.0.0/16")]);
    }

    private static ForwardedHeadersOptions BuildOptions(params (string Key, string? Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(
                setting => new KeyValuePair<string, string?>(setting.Key, setting.Value)))
            .Build();
        using var provider = new ServiceCollection().AddTrustedProxies(configuration).BuildServiceProvider();

        return provider.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
    }
}
