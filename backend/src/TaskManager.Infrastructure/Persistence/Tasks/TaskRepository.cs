using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TaskManager.Application.Abstractions.Tasks;
using TaskManager.Application.Tasks;
using TaskManager.Domain.Tasks;
using TaskManager.Infrastructure.Persistence.Configurations;

namespace TaskManager.Infrastructure.Persistence.Tasks;

internal sealed class TaskRepository(AppDbContext context) : ITaskRepository
{
    public async Task AddAsync(TaskItem task, CancellationToken cancellationToken = default)
    {
        var entry = context.Set<TaskItem>().Add(task);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        // The foreign key decides, not a prior read, so an account deleted in the meantime cannot get a task.
        catch (DbUpdateException exception) when (IsMissingOwner(exception))
        {
            // Otherwise the next save on this context would retry the insert.
            entry.State = EntityState.Detached;
            throw new TaskOwnerNotFoundException(exception);
        }
    }

    public Task<TaskItem?> FindForUpdateAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default) =>
        OwnedBy(id, ownerId).SingleOrDefaultAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        context.SaveChangesAsync(cancellationToken);

    public async Task<bool> DeleteAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default) =>
        await OwnedBy(id, ownerId).ExecuteDeleteAsync(cancellationToken) > 0;

    private IQueryable<TaskItem> OwnedBy(Guid id, Guid ownerId) =>
        context.Set<TaskItem>().Where(task => task.Id == id && task.OwnerId == ownerId);

    private static bool IsMissingOwner(DbUpdateException exception) =>
        // 547: a constraint was violated. SQL Server names the constraint only in the message.
        exception.InnerException is SqlException { Number: 547 } error
        && error.Message.Contains(TaskItemConfiguration.OwnerForeignKey, StringComparison.Ordinal);
}
