using FluentValidation;

namespace TaskManager.Application.Tasks;

/// <summary>The shape rules of a task, shared by create and update. The frontend applies the same rules.</summary>
internal static class TaskInputRules
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 2000;

    public static void AddTaskInputRules<T>(this AbstractValidator<T> validator)
        where T : ITaskInput
    {
        validator.RuleFor(input => input.Title == null ? "" : input.Title.Trim())
            .NotEmpty().WithMessage("Title is required.")
            .MaximumLength(TitleMaxLength).WithMessage($"Title must be at most {TitleMaxLength} characters.")
            .OverridePropertyName(nameof(ITaskInput.Title));

        validator.RuleFor(input => input.Description)
            .MaximumLength(DescriptionMaxLength)
            .WithMessage($"Description must be at most {DescriptionMaxLength} characters.");

        validator.RuleFor(input => input.Status)
            .IsInEnum().WithMessage("Status must be Todo, InProgress or Done.");

        validator.RuleFor(input => input.DueDate)
            .NotNull().WithMessage("Due date is required.");
    }
}
