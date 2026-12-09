using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using OpenTelemetry;
using OpenTelemetry.Instrumentation.AspNetCore;

namespace TaskManager.Api.Telemetry;

/// <summary>Sends requests, database calls, exceptions and logs to Application Insights.</summary>
public static class TelemetryExtensions
{
    private const string ConnectionStringKey = "APPLICATIONINSIGHTS_CONNECTION_STRING";
    private const string HealthPath = "/health";
    private const string ManagedIdentityClientIdKey = "AzureMonitor:ManagedIdentityClientId";

    /// <summary>
    /// Enabled only when an Application Insights connection string is configured. Without one nothing is registered,
    /// so development, the tests and the pipeline neither run an exporter nor contact any endpoint.
    /// </summary>
    public static IServiceCollection AddTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration[ConnectionStringKey]))
        {
            return services;
        }

        var managedIdentityClientId = configuration[ManagedIdentityClientIdKey];

        services.AddOpenTelemetry().UseAzureMonitor(options =>
        {
            options.ConnectionString = configuration[ConnectionStringKey];
            // The volume is tiny and the daily cap is the safeguard, so nothing is sampled out.
            options.SamplingRatio = 1.0f;
            options.TracesPerSecond = null;

            // Ingestion accepts only an Entra token. Without a client id the connection string alone is used, which
            // works against a resource that still allows local authentication.
            if (!string.IsNullOrWhiteSpace(managedIdentityClientId))
            {
                options.Credential = new ManagedIdentityCredential(
                    ManagedIdentityId.FromUserAssignedClientId(managedIdentityClientId));
            }
        });

        // Nothing calls /health on a schedule, but a manual check should not add noise.
        services.Configure<AspNetCoreTraceInstrumentationOptions>(options =>
            options.Filter = context => !context.Request.Path.StartsWithSegments(HealthPath));
        // SQL statement text is not recorded either. The distro's SqlClient instrumentation leaves it out by default
        // and does not expose the option, so the integration tests are what guards that.

        return services;
    }
}
