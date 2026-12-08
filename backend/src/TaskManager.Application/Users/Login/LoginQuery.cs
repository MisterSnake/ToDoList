using MediatR;
using TaskManager.Application.Abstractions.Users;

namespace TaskManager.Application.Users.Login;

/// <summary>
/// Exchanges an email and password for an access token. It is a query because issuing a token changes no state.
/// The values are nullable because a request can omit them.
/// </summary>
public sealed record LoginQuery(string? Email, string? Password) : IRequest<LoginResult>;

public sealed record LoginResult(string AccessToken, DateTimeOffset ExpiresAt, UserSummary User);
