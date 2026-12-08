using FluentValidation;
using TaskManager.Domain.Tasks;

namespace TaskManager.Application.Tasks.List;

public sealed class ListTasksQueryValidator : AbstractValidator<ListTasksQuery>
{
    public ListTasksQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1).WithMessage("Page must be at least 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, ListTasksQuery.MaxPageSize)
            .WithMessage($"Page size must be between 1 and {ListTasksQuery.MaxPageSize}.");

        // Not Enum.TryParse, which also accepts numbers and lists of names.
        RuleFor(query => query.Status)
            .Must(status => Enum.GetNames<TaskItemStatus>().Contains(status, StringComparer.Ordinal))
            .WithMessage("Status must be Todo, InProgress or Done.")
            .When(query => query.Status is not null);
    }
}
