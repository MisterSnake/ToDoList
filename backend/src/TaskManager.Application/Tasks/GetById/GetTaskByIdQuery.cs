using MediatR;
using TaskManager.Application.Abstractions.Tasks;

namespace TaskManager.Application.Tasks.GetById;

public sealed record GetTaskByIdQuery(Guid OwnerId, Guid Id) : IRequest<TaskDto>;

public sealed class GetTaskByIdQueryHandler(ITaskReader tasks) : IRequestHandler<GetTaskByIdQuery, TaskDto>
{
    public async Task<TaskDto> Handle(GetTaskByIdQuery request, CancellationToken cancellationToken) =>
        await tasks.GetByIdAsync(request.Id, request.OwnerId, cancellationToken)
            ?? throw new TaskNotFoundException();
}
