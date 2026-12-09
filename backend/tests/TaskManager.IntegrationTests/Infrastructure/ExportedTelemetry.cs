using System.Diagnostics;
using OpenTelemetry.Logs;

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>Telemetry captured in memory instead of being sent to Application Insights.</summary>
public sealed class ExportedTelemetry
{
    public List<Activity> Activities { get; } = [];

    public List<LogRecord> LogRecords { get; } = [];

    /// <summary>Activities stop after the response is written, so they are awaited rather than read at once.</summary>
    public async Task<Activity[]> WaitForActivitiesAsync(Func<Activity, bool> match, bool atLeastOne = true)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var found = Snapshot(Activities).Where(match).ToArray();
            if (found.Length > 0 || !atLeastOne)
            {
                return found;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        return [];
    }

    public async Task<LogRecord[]> WaitForLogRecordsAsync(Func<LogRecord, bool> match)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var found = Snapshot(LogRecords).Where(match).ToArray();
            if (found.Length > 0)
            {
                return found;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        return [];
    }

    public Activity[] AllActivities() => Snapshot(Activities);

    private static T[] Snapshot<T>(List<T> items)
    {
        lock (items)
        {
            return [.. items];
        }
    }
}
