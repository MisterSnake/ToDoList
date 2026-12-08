namespace TaskManager.Application.Tasks;

/// <summary>
/// The caller has no task with the requested id. A task of another user is reported the same way, so that ids
/// are not revealed.
/// </summary>
public sealed class TaskNotFoundException() : Exception("The task was not found.");
