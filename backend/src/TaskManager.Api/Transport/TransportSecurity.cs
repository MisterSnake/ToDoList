using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace TaskManager.Api.Transport;

/// <summary>Credentials and tokens travel only over HTTPS.</summary>
public static class TransportSecurity
{
    private const string KnownProxiesKey = "ForwardedHeaders:KnownProxies";
    private const string KnownNetworksKey = "ForwardedHeaders:KnownNetworks";

    /// <summary>
    /// Limits which peers may state the original scheme and client IP in forwarded headers. The headers are read
    /// only when <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> is <c>true</c>, which makes the framework add the
    /// middleware ahead of all others. The framework then trusts every peer, which would let any client fake its
    /// IP and so escape the rate limit. This replaces that with the configured proxies, or loopback if none are.
    /// </summary>
    public static IServiceCollection AddTrustedProxies(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // PostConfigure, so that it runs after the framework has cleared its own defaults.
        services.PostConfigure<ForwardedHeadersOptions>(options =>
        {
            var proxies = configuration.GetSection(KnownProxiesKey).Get<string[]>() ?? [];
            var networks = configuration.GetSection(KnownNetworksKey).Get<string[]>() ?? [];

            if (proxies.Length == 0 && networks.Length == 0)
            {
                proxies = [IPAddress.IPv6Loopback.ToString()];
                networks = ["127.0.0.0/8"];
            }

            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();

            foreach (var proxy in proxies)
            {
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }

            foreach (var network in networks)
            {
                options.KnownIPNetworks.Add(IPNetwork.Parse(network));
            }
        });

        return services;
    }

    public static WebApplication UseTransportSecurity(this WebApplication app)
    {
        // Not in Development, where a browser would remember to require HTTPS for every localhost application.
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        // Does nothing when no HTTPS port is known, as with the "http" launch profile.
        app.UseHttpsRedirection();

        return app;
    }
}
