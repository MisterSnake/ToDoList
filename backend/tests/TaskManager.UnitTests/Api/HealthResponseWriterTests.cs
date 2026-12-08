using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TaskManager.Api.Health;

namespace TaskManager.UnitTests.Api;

public class HealthResponseWriterTests
{
    [Theory]
    [InlineData(HealthStatus.Healthy, "Healthy")]
    [InlineData(HealthStatus.Unhealthy, "Unhealthy")]
    public async Task Body_contains_the_overall_status_and_the_status_of_each_entry(
        HealthStatus status, string expected)
    {
        var report = ReportWith(new HealthReportEntry(status, null, TimeSpan.Zero, null, null));

        var (contentType, body) = await WriteAsync(report);

        contentType.ShouldNotBeNull().ShouldStartWith("application/json");
        using var json = JsonDocument.Parse(body);
        json.RootElement.GetProperty("status").GetString().ShouldBe(expected);
        json.RootElement.GetProperty("entries").GetProperty("database").GetProperty("status").GetString()
            .ShouldBe(expected);
    }

    [Fact]
    public async Task Body_never_contains_exception_descriptions_or_data()
    {
        var exception = Thrown(new InvalidOperationException("Failed to connect to db.internal:5432"));
        var report = ReportWith(new HealthReportEntry(
            HealthStatus.Unhealthy,
            description: "Host=db.internal;Username=app;Password=hunter2",
            TimeSpan.FromSeconds(1),
            exception,
            data: new Dictionary<string, object> { ["connectionString"] = "Host=db.other;Password=swordfish" }));

        var (_, body) = await WriteAsync(report);

        // An exact match proves that nothing beyond the two statuses is written.
        body.ShouldBe("""{"status":"Unhealthy","entries":{"database":{"status":"Unhealthy"}}}""");
    }

    private static HealthReport ReportWith(HealthReportEntry databaseEntry) =>
        new(new Dictionary<string, HealthReportEntry> { ["database"] = databaseEntry }, TimeSpan.Zero);

    // Throwing gives the exception a stack trace, like one caught by a real check.
    private static Exception Thrown(Exception exception)
    {
        try
        {
            throw exception;
        }
        catch (Exception caught)
        {
            return caught;
        }
    }

    private static async Task<(string? ContentType, string Body)> WriteAsync(HealthReport report)
    {
        var context = new DefaultHttpContext();
        using var stream = new MemoryStream();
        context.Response.Body = stream;

        await HealthResponseWriter.WriteAsync(context, report);

        stream.Position = 0;
        using var reader = new StreamReader(stream);
        return (context.Response.ContentType, await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }
}
