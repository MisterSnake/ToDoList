using MediatR;

namespace TaskManager.Application.Users.Register;

/// <summary>
/// Creates an account. It succeeds whether or not the email is already registered, so that the outcome does not
/// reveal which accounts exist. The values are nullable because a request can omit them.
/// </summary>
public sealed record RegisterUserCommand(string? Email, string? DisplayName, string? Password) : IRequest;
