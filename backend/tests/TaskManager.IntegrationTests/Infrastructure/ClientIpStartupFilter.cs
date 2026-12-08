using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>
/// The in-memory server has no connection, so a test states the address of the connecting peer with a header.
/// </summary>
public sealed class ClientIpStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Client-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            if (context.Request.Headers.TryGetValue(Header, out var address))
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(address.ToString());
            }

            return nextMiddleware(context);
        });
        next(app);
    };
}

public static class ClientIpExtensions
{
    // First in the list, so that it runs before every other middleware, including the forwarded headers one.
    public static IWebHostBuilder UseStatedClientIp(this IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services =>
            services.Insert(0, ServiceDescriptor.Singleton<IStartupFilter, ClientIpStartupFilter>()));
}
