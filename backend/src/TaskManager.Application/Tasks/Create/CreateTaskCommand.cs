using MediatR;
using TaskManager.Domain.Tasks;

namespace TaskManager.Application.Tasks.Create;

/// <summary>Creates a task. <paramref name="OwnerId"/> comes from the access token, never from the request body.</summary>
public sealed record CreateTaskCommand(
    Guid OwnerId,
    string? Title,
    string? Description,
    TaskItemStatus? Status,
    DateOnly? DueDate)
    : IRequest<TaskDto>, ITaskInput;
