using MediatR;
using TaskManager.Application.Abstractions.Tasks;
using TaskManager.Domain.Tasks;

namespace TaskManager.Application.Tasks.Create;

public sealed class CreateTaskCommandHandler(ITaskRepository tasks, TimeProvider timeProvider)
    : IRequestHandler<CreateTaskCommand, TaskDto>
{
    public async Task<TaskDto> Handle(CreateTaskCommand request, CancellationToken cancellationToken)
    {
        // The validator has already rejected missing values.
        var task = TaskItem.Create(
            request.OwnerId,
            request.Title!,
            request.Description,
            request.Status ?? TaskItemStatus.Todo,
            request.DueDate!.Value,
            timeProvider.TimestampNow());

        await tasks.AddAsync(task, cancellationToken);

        return TaskDto.From(task);
    }
}
