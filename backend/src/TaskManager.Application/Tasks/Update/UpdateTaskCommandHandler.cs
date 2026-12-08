using FluentValidation;
using FluentValidation.Results;
using MediatR;
using TaskManager.Application.Abstractions.Tasks;

namespace TaskManager.Application.Tasks.Update;

public sealed class UpdateTaskCommandHandler(ITaskRepository tasks, TimeProvider timeProvider)
    : IRequestHandler<UpdateTaskCommand, TaskDto>
{
    public async Task<TaskDto> Handle(UpdateTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await tasks.FindForUpdateAsync(request.Id, request.OwnerId, cancellationToken)
            ?? throw new TaskNotFoundException();

        // The validator has already rejected missing values.
        var dueDate = request.DueDate!.Value;

        // Only a changed date is checked, so that an overdue task can still be edited or completed.
        if (dueDate != task.DueDate
            && !DueDatePolicy.IsAcceptable(dueDate, DueDatePolicy.TodayUtc(timeProvider)))
        {
            throw new ValidationException(
                [new ValidationFailure(nameof(UpdateTaskCommand.DueDate), DueDatePolicy.ErrorMessage)]);
        }

        task.Update(
            request.Title!,
            request.Description,
            request.Status!.Value,
            dueDate,
            timeProvider.TimestampNow());

        await tasks.SaveChangesAsync(cancellationToken);

        return TaskDto.From(task);
    }
}
