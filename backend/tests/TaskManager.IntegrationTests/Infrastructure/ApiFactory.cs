using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>Hosts the real API in memory against the given database, plus the test-only endpoints.</summary>
public sealed class ApiFactory(
    string connectionString,
    string environment = "Development",
    int authPermitLimit = ApiFactory.UnthrottledPermitLimit,
    string? telemetryConnectionString = null)
    : WebApplicationFactory<Program>
{
    // Every in-memory request comes from the same client, so the real limit would throttle ordinary tests.
    private const int UnthrottledPermitLimit = 10_000;

    // Random per run, and shared by all factories so that they can verify each other's password hashes.
    private static readonly string Pepper = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static readonly string SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public TestRequestRecorder Recorder { get; } = new();

    /// <summary>What telemetry would have sent. Filled only when a telemetry connection string is given.</summary>
    public ExportedTelemetry Telemetry { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("PasswordHashing:Pepper", Pepper);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting(
            "RateLimiting:Auth:PermitLimit", authPermitLimit.ToString(CultureInfo.InvariantCulture));
        if (telemetryConnectionString is not null)
        {
            builder.UseSetting("APPLICATIONINSIGHTS_CONNECTION_STRING", telemetryConnectionString);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddTestEndpoints(Recorder);
            if (telemetryConnectionString is not null)
            {
                // Captures in memory what the real exporter would send.
                services.AddOpenTelemetry()
                    .WithTracing(tracing => tracing.AddInMemoryExporter(Telemetry.Activities))
                    .WithLogging(logging => logging.AddInMemoryExporter(Telemetry.LogRecords));
            }
        });
    }
}
