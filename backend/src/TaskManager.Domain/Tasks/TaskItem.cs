namespace TaskManager.Domain.Tasks;

/// <summary>
/// A personal task of one user. It is not called <c>Task</c>, to avoid clashing with
/// <see cref="System.Threading.Tasks.Task"/>.
/// </summary>
public sealed class TaskItem
{
    private TaskItem(
        Guid id,
        Guid ownerId,
        string title,
        string? description,
        TaskItemStatus status,
        DateOnly dueDate,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt)
    {
        Id = id;
        OwnerId = ownerId;
        Title = title;
        Description = description;
        Status = status;
        DueDate = dueDate;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public Guid Id { get; private set; }

    public Guid OwnerId { get; private set; }

    public string Title { get; private set; }

    public string? Description { get; private set; }

    public TaskItemStatus Status { get; private set; }

    public DateOnly DueDate { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Creates a new task. Input must already be validated.</summary>
    public static TaskItem Create(
        Guid ownerId,
        string title,
        string? description,
        TaskItemStatus status,
        DateOnly dueDate,
        DateTimeOffset now) =>
        new(
            Guid.CreateVersion7(),
            ownerId,
            title.Trim(),
            NormalizeDescription(description),
            status,
            dueDate,
            now,
            now);

    /// <summary>Replaces the editable values. Input must already be validated.</summary>
    public void Update(
        string title,
        string? description,
        TaskItemStatus status,
        DateOnly dueDate,
        DateTimeOffset now)
    {
        Title = title.Trim();
        Description = NormalizeDescription(description);
        Status = status;
        DueDate = dueDate;
        UpdatedAt = now;
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description;
}
