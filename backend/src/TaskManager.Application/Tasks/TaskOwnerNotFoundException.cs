namespace TaskManager.Application.Tasks;

/// <summary>A task was to be created for an account that no longer exists, for example with an old token.</summary>
public sealed class TaskOwnerNotFoundException(Exception? innerException = null)
    : Exception("The owner of the task has no account.", innerException);
