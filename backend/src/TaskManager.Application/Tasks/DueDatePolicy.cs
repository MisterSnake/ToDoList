namespace TaskManager.Application.Tasks;

/// <summary>The one definition of "a due date cannot be in the past", shared by create and update.</summary>
public static class DueDatePolicy
{
    public const string ErrorMessage = "Due date cannot be in the past.";

    /// <summary>
    /// Allows one day before the current UTC date, so that users west of UTC can choose their local today.
    /// </summary>
    public static bool IsAcceptable(DateOnly dueDate, DateOnly todayUtc) => dueDate >= todayUtc.AddDays(-1);

    public static DateOnly TodayUtc(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
}
