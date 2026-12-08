using TaskManager.Application.Common;
using TaskManager.Application.Tasks;
using TaskManager.Domain.Tasks;

namespace TaskManager.Application.Abstractions.Tasks;

/// <summary>The read side of task storage. Every read is limited to one owner.</summary>
public interface ITaskReader
{
    /// <summary>Returns the owner's task, or <c>null</c> when the owner has no task with this id.</summary>
    Task<TaskDto?> GetByIdAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns one page of the owner's tasks, ordered by due date and then creation time. The database applies
    /// the pagination.
    /// </summary>
    Task<PagedResult<TaskDto>> ListAsync(
        Guid ownerId,
        TaskItemStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
