using FluentValidation;
using NSubstitute;
using TaskManager.Application.Abstractions.Tasks;
using TaskManager.Application.Tasks;
using TaskManager.Application.Tasks.Update;
using TaskManager.Domain.Tasks;
using TaskManager.UnitTests.Application.Users;

namespace TaskManager.UnitTests.Application.Tasks;

public class UpdateTaskCommandHandlerTests
{
    private static readonly DateOnly PastDate = TaskInputs.Today.AddDays(-30);
    private static readonly DateTimeOffset Later = TaskInputs.Now.AddHours(1);

    private readonly ITaskRepository _tasks = Substitute.For<ITaskRepository>();
    private readonly Guid _ownerId = Guid.NewGuid();

    [Fact]
    public async Task A_task_the_owner_does_not_have_is_not_found_and_nothing_is_saved()
    {
        var command = CommandFor(Guid.NewGuid(), TaskInputs.Today);

        await Should.ThrowAsync<TaskNotFoundException>(() => HandleAsync(command));

        await NothingIsSavedAsync();
    }

    [Fact]
    public async Task An_unchanged_past_due_date_is_accepted_and_saved()
    {
        var task = StoredTask(PastDate);

        var result = await HandleAsync(CommandFor(task.Id, PastDate));

        result.Status.ShouldBe(TaskItemStatus.Done);
        task.Status.ShouldBe(TaskItemStatus.Done);
        await _tasks.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Moving_the_due_date_into_the_past_fails_on_the_due_date_and_saves_nothing()
    {
        var task = StoredTask(TaskInputs.Today);
        var originalTitle = task.Title;

        var exception = await Should.ThrowAsync<ValidationException>(
            () => HandleAsync(CommandFor(task.Id, TaskInputs.Today.AddDays(-2))));

        exception.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe("DueDate");
        task.Title.ShouldBe(originalTitle);
        task.DueDate.ShouldBe(TaskInputs.Today);
        await NothingIsSavedAsync();
    }

    [Fact]
    public async Task An_acceptable_new_due_date_updates_the_task_at_the_current_time()
    {
        var task = StoredTask(PastDate);
        var command = CommandFor(task.Id, TaskInputs.Today.AddDays(-1));

        var result = await HandleAsync(command);

        result.ShouldBe(TaskDto.From(task));
        result.Title.ShouldBe(command.Title);
        result.DueDate.ShouldBe(TaskInputs.Today.AddDays(-1));
        result.UpdatedAt.ShouldBe(Later);
        result.CreatedAt.ShouldBe(TaskInputs.Now);
        await _tasks.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private TaskItem StoredTask(DateOnly dueDate)
    {
        var task = TaskInputs.Task(_ownerId, dueDate);
        _tasks.FindForUpdateAsync(task.Id, _ownerId, Arg.Any<CancellationToken>()).Returns(task);
        return task;
    }

    private UpdateTaskCommand CommandFor(Guid id, DateOnly dueDate) =>
        new(_ownerId, id, TaskInputs.Title(), TaskInputs.Description(), TaskItemStatus.Done, dueDate);

    private Task<TaskDto> HandleAsync(UpdateTaskCommand command) =>
        new UpdateTaskCommandHandler(_tasks, new FixedTimeProvider(Later))
            .Handle(command, TestContext.Current.CancellationToken);

    private Task NothingIsSavedAsync() => _tasks.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
}
