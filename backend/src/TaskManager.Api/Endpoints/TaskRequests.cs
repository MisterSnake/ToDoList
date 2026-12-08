using TaskManager.Domain.Tasks;

namespace TaskManager.Api.Endpoints;

// The bodies have no owner: it comes only from the access token, so a client cannot state it. The values are
// nullable because a request can omit them.

public sealed record CreateTaskRequest(string? Title, string? Description, TaskItemStatus? Status, DateOnly? DueDate);

public sealed record UpdateTaskRequest(string? Title, string? Description, TaskItemStatus? Status, DateOnly? DueDate);
