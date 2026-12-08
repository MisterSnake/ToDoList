using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TaskManager.Api.Health;

/// <summary>
/// Writes <c>{ status, entries: { name: { status } } }</c>. Only statuses are written: the endpoint is
/// anonymous, so exceptions, descriptions and data must never reach the response.
/// </summary>
public static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext httpContext, HealthReport report)
    {
        var response = new HealthResponse(
            report.Status.ToString(),
            report.Entries.ToDictionary(
                entry => entry.Key,
                entry => new HealthEntryResponse(entry.Value.Status.ToString())));

        return httpContext.Response.WriteAsJsonAsync(response, httpContext.RequestAborted);
    }

    private sealed record HealthResponse(string Status, IReadOnlyDictionary<string, HealthEntryResponse> Entries);

    private sealed record HealthEntryResponse(string Status);
}
