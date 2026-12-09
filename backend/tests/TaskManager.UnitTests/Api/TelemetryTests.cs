using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using TaskManager.Api.Telemetry;

namespace TaskManager.UnitTests.Api;

public class TelemetryTests
{
    private const string ConnectionStringKey = "APPLICATIONINSIGHTS_CONNECTION_STRING";
    private const string ClientIdKey = "AzureMonitor:ManagedIdentityClientId";

    // The ingestion endpoint is unreachable on purpose: these tests must never send anything.
    private const string ConnectionString =
        "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=http://127.0.0.1:9/";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Nothing_is_registered_without_a_connection_string(string? connectionString)
    {
        using var provider = Build((ConnectionStringKey, connectionString));

        provider.GetService<TracerProvider>().ShouldBeNull();
        provider.GetService<MeterProvider>().ShouldBeNull();
        provider.GetServices<ILoggerProvider>().OfType<OpenTelemetryLoggerProvider>().ShouldBeEmpty();
    }

    [Fact]
    public void Traces_metrics_and_logs_are_registered_with_a_connection_string()
    {
        using var provider = Build((ConnectionStringKey, ConnectionString));

        provider.GetService<TracerProvider>().ShouldNotBeNull();
        provider.GetService<MeterProvider>().ShouldNotBeNull();
        provider.GetServices<ILoggerProvider>().OfType<OpenTelemetryLoggerProvider>().ShouldHaveSingleItem();
    }

    [Fact]
    public void The_managed_identity_with_the_configured_client_id_signs_the_ingestion()
    {
        using var provider = Build((ConnectionStringKey, ConnectionString), (ClientIdKey, "client-id-1"));

        provider.GetRequiredService<IOptions<AzureMonitorOptions>>().Value.Credential
            .ShouldBeOfType<ManagedIdentityCredential>();
    }

    [Fact]
    public void No_credential_is_set_without_a_client_id()
    {
        using var provider = Build((ConnectionStringKey, ConnectionString));

        provider.GetRequiredService<IOptions<AzureMonitorOptions>>().Value.Credential.ShouldBeNull();
    }

    [Fact]
    public void Everything_is_sampled()
    {
        using var provider = Build((ConnectionStringKey, ConnectionString));

        var options = provider.GetRequiredService<IOptions<AzureMonitorOptions>>().Value;

        options.SamplingRatio.ShouldBe(1.0f);
        options.TracesPerSecond.ShouldBeNull();
    }

    private static ServiceProvider Build(params (string Key, string? Value)[] settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings.Select(s =>
            new KeyValuePair<string, string?>(s.Key, s.Value))).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTelemetry(configuration);

        return services.BuildServiceProvider();
    }
}
