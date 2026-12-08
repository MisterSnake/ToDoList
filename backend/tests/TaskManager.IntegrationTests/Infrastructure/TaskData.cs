using Bogus;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application.Abstractions.Tasks;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Domain.Tasks;

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>Stores users and tasks through the real write side.</summary>
public static class TaskData
{
    /// <summary>Whole seconds, so that the database keeps it exactly.</summary>
    public static readonly DateTimeOffset CreatedAt = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public static TaskItem Task(
        Guid ownerId,
        DateOnly? dueDate = null,
        TaskItemStatus status = TaskItemStatus.Todo,
        DateTimeOffset? createdAt = null) =>
        TaskItem.Create(
            ownerId,
            new Faker().Lorem.Letter(30),
            new Faker().Lorem.Sentence(),
            status,
            dueDate ?? new DateOnly(2027, 1, 15),
            createdAt ?? CreatedAt);

    /// <summary>Runs one operation in its own scope, as a request would.</summary>
    public static async Task<T> WithRepositoryAsync<T>(
        this ServiceProvider provider, Func<ITaskRepository, Task<T>> operation)
    {
        await using var scope = provider.CreateAsyncScope();

        return await operation(scope.ServiceProvider.GetRequiredService<ITaskRepository>());
    }

    public static Task<bool> AddTasksAsync(this ServiceProvider provider, params TaskItem[] tasks) =>
        provider.WithRepositoryAsync(async repository =>
        {
            foreach (var task in tasks)
            {
                await repository.AddAsync(task, CancellationToken);
            }

            return true;
        });

    public static async Task<Guid> AddUserAsync(this ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var user = TestData.User();
        await scope.ServiceProvider.GetRequiredService<IUserRepository>().TryAddAsync(user, CancellationToken);

        return user.Id;
    }
}
