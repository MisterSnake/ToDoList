using MediatR;
using TaskManager.Domain.Tasks;

namespace TaskManager.Application.Tasks.Update;

/// <summary>Replaces a task. <paramref name="OwnerId"/> comes from the access token, never from the request body.</summary>
public sealed record UpdateTaskCommand(
    Guid OwnerId,
    Guid Id,
    string? Title,
    string? Description,
    TaskItemStatus? Status,
    DateOnly? DueDate)
    : IRequest<TaskDto>, ITaskInput;
