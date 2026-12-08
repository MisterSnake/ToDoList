using NSubstitute;
using TaskManager.Application.Abstractions.Tasks;
using TaskManager.Application.Common;
using TaskManager.Application.Tasks;
using TaskManager.Application.Tasks.Delete;
using TaskManager.Application.Tasks.GetById;
using TaskManager.Application.Tasks.List;
using TaskManager.Domain.Tasks;

namespace TaskManager.UnitTests.Application.Tasks;

public class DeleteAndReadTaskHandlerTests
{
    private readonly ITaskRepository _repository = Substitute.For<ITaskRepository>();
    private readonly ITaskReader _reader = Substitute.For<ITaskReader>();
    private readonly Guid _ownerId = Guid.NewGuid();
    private readonly Guid _taskId = Guid.NewGuid();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Delete_completes_when_the_owners_task_was_deleted()
    {
        _repository.DeleteAsync(_taskId, _ownerId, Arg.Any<CancellationToken>()).Returns(true);

        await Should.NotThrowAsync(DeleteAsync);

        await _repository.Received(1).DeleteAsync(_taskId, _ownerId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_reports_a_task_the_owner_does_not_have_as_not_found()
    {
        _repository.DeleteAsync(_taskId, _ownerId, Arg.Any<CancellationToken>()).Returns(false);

        await Should.ThrowAsync<TaskNotFoundException>(DeleteAsync);
    }

    [Fact]
    public async Task GetById_returns_the_task_of_the_owner()
    {
        var task = TaskDto.From(TaskInputs.Task(_ownerId, TaskInputs.Today));
        _reader.GetByIdAsync(_taskId, _ownerId, Arg.Any<CancellationToken>()).Returns(task);

        (await GetByIdAsync()).ShouldBe(task);
    }

    [Fact]
    public async Task GetById_reports_a_task_the_owner_does_not_have_as_not_found()
    {
        await Should.ThrowAsync<TaskNotFoundException>(GetByIdAsync);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("Done", TaskItemStatus.Done)]
    public async Task List_passes_the_owner_filter_and_page_to_the_reader(string? status, TaskItemStatus? expected)
    {
        var page = new PagedResult<TaskDto>([], 3, 10, 7);
        _reader.ListAsync(_ownerId, expected, 3, 10, Arg.Any<CancellationToken>()).Returns(page);

        var result = await new ListTasksQueryHandler(_reader)
            .Handle(new ListTasksQuery(_ownerId, 3, 10, status), CancellationToken);

        result.ShouldBeSameAs(page);
    }

    private Task DeleteAsync() =>
        new DeleteTaskCommandHandler(_repository)
            .Handle(new DeleteTaskCommand(_ownerId, _taskId), CancellationToken);

    private Task<TaskDto> GetByIdAsync() =>
        new GetTaskByIdQueryHandler(_reader)
            .Handle(new GetTaskByIdQuery(_ownerId, _taskId), CancellationToken);
}
