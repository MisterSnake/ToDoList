using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.SqlClient;
using TaskManager.Application.Tasks;
using TaskManager.Domain.Tasks;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public sealed class TaskRepositoryTests(SqlServerContainerFixture sqlServer) : IAsyncDisposable
{
    private readonly ServiceProvider _provider = InfrastructureServices.Build(sqlServer.ConnectionString);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private sealed record Row(string Title, string? Description, string Status, DateTime DueDate);

    [Fact]
    public async Task AddAsync_saves_the_task()
    {
        var ownerId = await _provider.AddUserAsync();
        var task = TaskData.Task(ownerId, new DateOnly(2027, 3, 4), TaskItemStatus.InProgress);

        await _provider.AddTasksAsync(task);

        (await RowAsync(task.Id)).ShouldBe(
            new Row(task.Title, task.Description, "InProgress", new DateTime(2027, 3, 4)));
    }

    [Fact]
    public async Task AddAsync_reports_an_owner_without_an_account_and_saves_nothing()
    {
        var task = TaskData.Task(Guid.NewGuid());

        await Should.ThrowAsync<TaskOwnerNotFoundException>(() => _provider.AddTasksAsync(task));

        (await RowAsync(task.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task FindForUpdateAsync_returns_the_owners_task_and_saving_persists_its_changes()
    {
        var ownerId = await _provider.AddUserAsync();
        var task = TaskData.Task(ownerId);
        await _provider.AddTasksAsync(task);

        await _provider.WithRepositoryAsync(async repository =>
        {
            var found = await repository.FindForUpdateAsync(task.Id, ownerId, CancellationToken);
            found.ShouldNotBeNull().Title.ShouldBe(task.Title);

            found.Update(
                "Changed", null, TaskItemStatus.Done, new DateOnly(2027, 5, 6), TaskData.CreatedAt.AddHours(1));
            await repository.SaveChangesAsync(CancellationToken);
            return true;
        });

        (await RowAsync(task.Id)).ShouldBe(new Row("Changed", null, "Done", new DateTime(2027, 5, 6)));
    }

    [Fact]
    public async Task FindForUpdateAsync_returns_null_for_another_owner_or_an_unknown_id()
    {
        var ownerId = await _provider.AddUserAsync();
        var otherId = await _provider.AddUserAsync();
        var task = TaskData.Task(ownerId);
        await _provider.AddTasksAsync(task);

        (await FindAsync(task.Id, otherId)).ShouldBeNull();
        (await FindAsync(Guid.NewGuid(), ownerId)).ShouldBeNull();
    }

    [Fact]
    public async Task DeleteAsync_removes_the_owners_task_and_returns_true()
    {
        var ownerId = await _provider.AddUserAsync();
        var task = TaskData.Task(ownerId);
        await _provider.AddTasksAsync(task);

        (await DeleteAsync(task.Id, ownerId)).ShouldBeTrue();

        (await RowAsync(task.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task DeleteAsync_removes_nothing_for_another_owner_or_an_unknown_id()
    {
        var ownerId = await _provider.AddUserAsync();
        var otherId = await _provider.AddUserAsync();
        var task = TaskData.Task(ownerId);
        await _provider.AddTasksAsync(task);

        (await DeleteAsync(task.Id, otherId)).ShouldBeFalse();
        (await DeleteAsync(Guid.NewGuid(), ownerId)).ShouldBeFalse();

        (await RowAsync(task.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Deleting_a_user_deletes_their_tasks()
    {
        var ownerId = await _provider.AddUserAsync();
        var task = TaskData.Task(ownerId);
        await _provider.AddTasksAsync(task);
        await using var connection = new SqlConnection(sqlServer.ConnectionString);

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM users WHERE id = @ownerId", new { ownerId }, cancellationToken: CancellationToken));

        (await RowAsync(task.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task The_database_rejects_a_status_outside_the_three_names()
    {
        var ownerId = await _provider.AddUserAsync();
        await using var connection = new SqlConnection(sqlServer.ConnectionString);

        var exception = await Should.ThrowAsync<SqlException>(() => connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO tasks (id, owner_id, title, status, due_date, created_at, updated_at)
            VALUES (NEWID(), @ownerId, 'Title', 'Archived', '2027-01-01', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET())
            """,
            new { ownerId },
            cancellationToken: CancellationToken)));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain("ck_tasks_status");
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();

    private Task<TaskItem?> FindAsync(Guid id, Guid ownerId) =>
        _provider.WithRepositoryAsync(repository => repository.FindForUpdateAsync(id, ownerId, CancellationToken));

    private Task<bool> DeleteAsync(Guid id, Guid ownerId) =>
        _provider.WithRepositoryAsync(repository => repository.DeleteAsync(id, ownerId, CancellationToken));

    private async Task<Row?> RowAsync(Guid id)
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);
        var rows = await connection.QueryAsync<(string, string?, string, DateTime)>(new CommandDefinition(
            "SELECT title, description, status, CAST(due_date AS datetime2) FROM tasks WHERE id = @id",
            new { id },
            cancellationToken: CancellationToken));

        return rows.Select(row => new Row(row.Item1, row.Item2, row.Item3, row.Item4)).SingleOrDefault();
    }
}
