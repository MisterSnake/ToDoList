using TaskManager.Application.Tasks;
using TaskManager.Domain.Tasks;

namespace TaskManager.Application.Abstractions.Tasks;

/// <summary>The write side of task storage. A stored task is reachable only together with its owner's id.</summary>
public interface ITaskRepository
{
    /// <summary>Saves a new task.</summary>
    /// <exception cref="TaskOwnerNotFoundException">The owner has no account.</exception>
    Task AddAsync(TaskItem task, CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads the owner's task to change it, or returns <c>null</c> when the owner has no task with this id.
    /// Changes are persisted by <see cref="SaveChangesAsync"/>.
    /// </summary>
    Task<TaskItem?> FindForUpdateAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Deletes the owner's task. Returns <c>false</c> when the owner has no task with this id.</summary>
    Task<bool> DeleteAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default);
}
