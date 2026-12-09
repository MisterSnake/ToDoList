using OpenTelemetry.Trace;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>The tests, like local development, send nothing: no connection string means no telemetry.</summary>
public class TelemetryDisabledTests(SqlServerContainerFixture sqlServer)
{
    [Fact]
    public async Task The_default_host_registers_no_telemetry()
    {
        await using var factory = new ApiFactory(sqlServer.ConnectionString);
        using var client = factory.CreateClient();

        (await client.GetAsync("/health", TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();

        factory.Services.GetService<TracerProvider>().ShouldBeNull();
    }
}
