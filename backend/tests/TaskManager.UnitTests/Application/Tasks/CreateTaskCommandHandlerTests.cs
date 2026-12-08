using NSubstitute;
using TaskManager.Application.Abstractions.Tasks;
using TaskManager.Application.Tasks;
using TaskManager.Application.Tasks.Create;
using TaskManager.Domain.Tasks;
using TaskManager.UnitTests.Application.Users;

namespace TaskManager.UnitTests.Application.Tasks;

public class CreateTaskCommandHandlerTests
{
    private readonly ITaskRepository _tasks = Substitute.For<ITaskRepository>();

    private readonly CreateTaskCommand _command = new(
        Guid.NewGuid(), TaskInputs.Title(), TaskInputs.Description(), TaskItemStatus.InProgress, TaskInputs.Today);

    private TaskItem? _saved;

    public CreateTaskCommandHandlerTests() =>
        _tasks.AddAsync(Arg.Do<TaskItem>(task => _saved = task), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

    [Fact]
    public async Task The_task_is_built_from_the_command_and_the_current_time_and_saved()
    {
        await HandleAsync(_command);

        _saved.ShouldNotBeNull();
        _saved.OwnerId.ShouldBe(_command.OwnerId);
        _saved.Title.ShouldBe(_command.Title);
        _saved.Description.ShouldBe(_command.Description);
        _saved.Status.ShouldBe(TaskItemStatus.InProgress);
        _saved.DueDate.ShouldBe(TaskInputs.Today);
        _saved.CreatedAt.ShouldBe(TaskInputs.Now);
        await _tasks.Received(1).AddAsync(Arg.Any<TaskItem>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_status_defaults_to_Todo()
    {
        var result = await HandleAsync(_command with { Status = null });

        result.Status.ShouldBe(TaskItemStatus.Todo);
        _saved!.Status.ShouldBe(TaskItemStatus.Todo);
    }

    [Fact]
    public async Task The_result_describes_the_saved_task()
    {
        var result = await HandleAsync(_command);

        result.ShouldBe(TaskDto.From(_saved!));
    }

    // PostgreSQL keeps microseconds, so a finer time would differ between this response and a later read.
    [Fact]
    public async Task Timestamps_are_limited_to_the_precision_of_the_database()
    {
        var result = await HandleAsync(_command, TaskInputs.Now.AddTicks(1_234_567));

        result.CreatedAt.ShouldBe(TaskInputs.Now.AddTicks(1_234_560));
        result.UpdatedAt.ShouldBe(result.CreatedAt);
    }

    private Task<TaskDto> HandleAsync(CreateTaskCommand command, DateTimeOffset? now = null) =>
        new CreateTaskCommandHandler(_tasks, new FixedTimeProvider(now ?? TaskInputs.Now))
            .Handle(command, TestContext.Current.CancellationToken);
}
