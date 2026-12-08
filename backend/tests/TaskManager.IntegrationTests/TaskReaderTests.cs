using System.Data.SqlTypes;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application.Abstractions.Tasks;
using TaskManager.Application.Common;
using TaskManager.Application.Tasks;
using TaskManager.Domain.Tasks;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>The Dapper read side, over rows written by the EF Core write side.</summary>
public sealed class TaskReaderTests(SqlServerContainerFixture sqlServer) : IAsyncDisposable
{
    private static readonly DateOnly FirstDay = new(2027, 1, 1);

    private readonly ServiceProvider _provider = InfrastructureServices.Build(sqlServer.ConnectionString);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private ITaskReader Reader => _provider.GetRequiredService<ITaskReader>();

    [Theory]
    [InlineData(TaskItemStatus.Todo)]
    [InlineData(TaskItemStatus.InProgress)]
    [InlineData(TaskItemStatus.Done)]
    public async Task GetByIdAsync_returns_every_field_of_the_owners_task(TaskItemStatus status)
    {
        var ownerId = await _provider.AddUserAsync();
        var task = TaskData.Task(ownerId, new DateOnly(2027, 2, 28), status);
        await _provider.AddTasksAsync(task);

        var result = await Reader.GetByIdAsync(task.Id, ownerId, CancellationToken);

        result.ShouldBe(TaskDto.From(task));
    }

    [Fact]
    public async Task GetByIdAsync_returns_a_missing_description_as_null()
    {
        var ownerId = await _provider.AddUserAsync();
        var task = TaskItem.Create(ownerId, "Title", null, TaskItemStatus.Todo, FirstDay, TaskData.CreatedAt);
        await _provider.AddTasksAsync(task);

        var result = await Reader.GetByIdAsync(task.Id, ownerId, CancellationToken);

        result.ShouldNotBeNull().Description.ShouldBeNull();
    }

    [Fact]
    public async Task GetByIdAsync_returns_null_for_another_owner_or_an_unknown_id()
    {
        var ownerId = await _provider.AddUserAsync();
        var otherId = await _provider.AddUserAsync();
        var task = TaskData.Task(ownerId);
        await _provider.AddTasksAsync(task);

        (await Reader.GetByIdAsync(task.Id, otherId, CancellationToken)).ShouldBeNull();
        (await Reader.GetByIdAsync(Guid.NewGuid(), ownerId, CancellationToken)).ShouldBeNull();
    }

    [Fact]
    public async Task ListAsync_orders_by_due_date_then_creation_time_then_id()
    {
        var ownerId = await _provider.AddUserAsync();
        var later = TaskData.Task(ownerId, FirstDay.AddDays(2));
        var secondCreated = TaskData.Task(ownerId, FirstDay.AddDays(1), createdAt: TaskData.CreatedAt.AddMinutes(1));
        var firstCreated = TaskData.Task(ownerId, FirstDay.AddDays(1));
        var sameMoment = new[] { TaskData.Task(ownerId, FirstDay), TaskData.Task(ownerId, FirstDay) };
        await _provider.AddTasksAsync([later, secondCreated, firstCreated, .. sameMoment]);

        var result = await ListAsync(ownerId);

        // SqlGuid compares ids the way SQL Server sorts uniqueidentifier.
        Guid[] expected =
        [
            .. sameMoment.Select(task => task.Id).OrderBy(id => new SqlGuid(id)),
            firstCreated.Id,
            secondCreated.Id,
            later.Id,
        ];
        result.Items.Select(task => task.Id).ShouldBe(expected);
    }

    [Fact]
    public async Task ListAsync_returns_only_the_owners_tasks()
    {
        var ownerId = await _provider.AddUserAsync();
        var otherId = await _provider.AddUserAsync();
        var own = TaskData.Task(ownerId);
        await _provider.AddTasksAsync(own, TaskData.Task(otherId));

        var result = await ListAsync(ownerId);

        result.Items.ShouldBe([TaskDto.From(own)]);
        result.TotalCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(1, 0, 10)]
    [InlineData(2, 10, 10)]
    [InlineData(3, 20, 5)]
    [InlineData(4, 0, 0)]
    // Large enough to overflow a 32-bit offset.
    [InlineData(int.MaxValue, 0, 0)]
    public async Task ListAsync_returns_the_requested_slice_and_the_total(int page, int skipped, int count)
    {
        var ownerId = await _provider.AddUserAsync();
        var tasks = Enumerable.Range(0, 25).Select(day => TaskData.Task(ownerId, FirstDay.AddDays(day))).ToArray();
        await _provider.AddTasksAsync(tasks);

        var result = await ListAsync(ownerId, page: page, pageSize: 10);

        result.Items.Select(task => task.Id).ShouldBe(tasks.Skip(skipped).Take(count).Select(task => task.Id));
        (result.Page, result.PageSize, result.TotalCount).ShouldBe((page, 10, 25));
    }

    [Fact]
    public async Task ListAsync_filters_by_status_and_counts_only_the_matches()
    {
        var ownerId = await _provider.AddUserAsync();
        TaskItem[] done =
        [
            TaskData.Task(ownerId, FirstDay, TaskItemStatus.Done),
            TaskData.Task(ownerId, FirstDay.AddDays(1), TaskItemStatus.Done),
        ];
        await _provider.AddTasksAsync(
            [.. done, TaskData.Task(ownerId), TaskData.Task(ownerId, status: TaskItemStatus.InProgress)]);

        var result = await ListAsync(ownerId, TaskItemStatus.Done, pageSize: 1);

        result.Items.ShouldBe([TaskDto.From(done[0])]);
        result.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task ListAsync_returns_nothing_for_a_user_without_tasks()
    {
        var ownerId = await _provider.AddUserAsync();

        var result = await ListAsync(ownerId);

        result.Items.ShouldBeEmpty();
        result.TotalCount.ShouldBe(0);
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();

    private Task<PagedResult<TaskDto>> ListAsync(
        Guid ownerId, TaskItemStatus? status = null, int page = 1, int pageSize = 20) =>
        Reader.ListAsync(ownerId, status, page, pageSize, CancellationToken);
}
