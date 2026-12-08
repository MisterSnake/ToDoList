using Bogus;
using TaskManager.Domain.Tasks;

namespace TaskManager.UnitTests.Application.Tasks;

/// <summary>Shared values for the task tests.</summary>
internal static class TaskInputs
{
    public static readonly DateTimeOffset Now = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly Today = new(2026, 11, 28);

    public static string Title() => new Faker().Lorem.Letter(40);

    public static string Description() => new Faker().Lorem.Paragraph();

    public static TaskItem Task(Guid ownerId, DateOnly dueDate, DateTimeOffset? createdAt = null) =>
        TaskItem.Create(ownerId, Title(), Description(), TaskItemStatus.Todo, dueDate, createdAt ?? Now);
}
