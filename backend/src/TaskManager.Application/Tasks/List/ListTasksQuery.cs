using MediatR;
using TaskManager.Application.Common;

namespace TaskManager.Application.Tasks.List;

/// <summary>
/// One page of the owner's tasks. The status is a string so that an unknown value is reported as a validation
/// error on its field.
/// </summary>
public sealed record ListTasksQuery(
    Guid OwnerId,
    int Page = ListTasksQuery.DefaultPage,
    int PageSize = ListTasksQuery.DefaultPageSize,
    string? Status = null)
    : IRequest<PagedResult<TaskDto>>
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}
