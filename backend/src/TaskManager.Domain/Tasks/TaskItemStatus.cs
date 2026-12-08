namespace TaskManager.Domain.Tasks;

/// <summary>The progress of a task. The names are stored and exchanged as text.</summary>
public enum TaskItemStatus
{
    Todo,
    InProgress,
    Done,
}
