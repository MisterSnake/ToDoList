using MediatR;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions.Security;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Domain.Users;

namespace TaskManager.Application.Users.Register;

/// <summary>
/// New and already registered emails follow the same path: hash, then insert. There is deliberately no lookup
/// first. The expensive hashing step therefore always runs, so response time does not reveal which case it was,
/// and the database's unique index settles concurrent registrations.
/// </summary>
public sealed partial class RegisterUserCommandHandler(
    IPasswordHasher passwordHasher,
    IUserRepository users,
    TimeProvider timeProvider,
    ILogger<RegisterUserCommandHandler> logger)
    : IRequestHandler<RegisterUserCommand>
{
    public async Task Handle(RegisterUserCommand request, CancellationToken cancellationToken)
    {
        // The validator has already rejected missing values.
        var passwordHash = passwordHasher.Hash(request.Password!);
        var user = User.Create(request.Email!, request.DisplayName!, passwordHash, timeProvider.GetUtcNow());

        if (await users.TryAddAsync(user, cancellationToken))
        {
            LogAccountCreated(user.Id);
        }
        else
        {
            LogEmailAlreadyRegistered();
        }
    }

    // Neither message may include the email or the password.
    [LoggerMessage(Level = LogLevel.Information, Message = "Created account {UserId}.")]
    private partial void LogAccountCreated(Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Ignored a registration for an existing account.")]
    private partial void LogEmailAlreadyRegistered();
}
