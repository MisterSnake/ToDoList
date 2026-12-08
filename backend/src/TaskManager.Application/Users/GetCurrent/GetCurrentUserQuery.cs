using MediatR;
using TaskManager.Application.Abstractions.Users;

namespace TaskManager.Application.Users.GetCurrent;

/// <summary>Reads the user a token identifies. The result is <c>null</c> when that account no longer exists.</summary>
public sealed record GetCurrentUserQuery(Guid UserId) : IRequest<UserSummary?>;

public sealed class GetCurrentUserQueryHandler(IUserCredentialsReader users)
    : IRequestHandler<GetCurrentUserQuery, UserSummary?>
{
    public Task<UserSummary?> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken) =>
        users.FindByIdAsync(request.UserId, cancellationToken);
}
