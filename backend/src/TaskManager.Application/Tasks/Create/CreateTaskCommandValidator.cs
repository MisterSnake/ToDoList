using FluentValidation;

namespace TaskManager.Application.Tasks.Create;

public sealed class CreateTaskCommandValidator : AbstractValidator<CreateTaskCommand>
{
    public CreateTaskCommandValidator(TimeProvider timeProvider)
    {
        // One message per field: each rule chain stops at its first failure.
        RuleLevelCascadeMode = CascadeMode.Stop;

        this.AddTaskInputRules();

        RuleFor(command => command.DueDate)
            .Must(dueDate => DueDatePolicy.IsAcceptable(dueDate!.Value, DueDatePolicy.TodayUtc(timeProvider)))
            .WithMessage(DueDatePolicy.ErrorMessage)
            .When(command => command.DueDate is not null);
    }
}
