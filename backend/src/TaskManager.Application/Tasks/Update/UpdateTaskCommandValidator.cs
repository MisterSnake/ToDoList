using FluentValidation;

namespace TaskManager.Application.Tasks.Update;

/// <summary>
/// Checks only the shape. Whether the due date may be in the past depends on the stored one, so the handler
/// decides that.
/// </summary>
public sealed class UpdateTaskCommandValidator : AbstractValidator<UpdateTaskCommand>
{
    public UpdateTaskCommandValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        this.AddTaskInputRules();

        RuleFor(command => command.Status).NotNull().WithMessage("Status is required.");
    }
}
