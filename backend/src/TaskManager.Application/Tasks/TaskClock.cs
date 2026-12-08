namespace TaskManager.Application.Tasks;

internal static class TaskClock
{
    /// <summary>
    /// The current time at the precision the database keeps, so that a task returned by a write is identical to
    /// the same task read back.
    /// </summary>
    public static DateTimeOffset TimestampNow(this TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
