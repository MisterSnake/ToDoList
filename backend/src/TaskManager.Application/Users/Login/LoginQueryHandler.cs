using MediatR;
using TaskManager.Application.Abstractions.Security;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Domain.Users;

namespace TaskManager.Application.Users.Login;

public sealed class LoginQueryHandler(
    IUserCredentialsReader users,
    IPasswordHasher passwordHasher,
    IAccessTokenIssuer tokenIssuer)
    : IRequestHandler<LoginQuery, LoginResult>
{
    public async Task<LoginResult> Handle(LoginQuery request, CancellationToken cancellationToken)
    {
        // The validator has already rejected missing values.
        var user = await users.FindByEmailAsync(EmailNormalizer.Normalize(request.Email!), cancellationToken);

        // An unknown email is verified too, against a hash that nothing matches, so that both kinds of failure
        // cost the same and response time does not reveal which one happened.
        var passwordMatches = passwordHasher.Verify(request.Password!, user?.PasswordHash ?? passwordHasher.DummyHash);

        if (user is null || !passwordMatches)
        {
            throw new InvalidCredentialsException();
        }

        var token = tokenIssuer.Issue(user.Id, user.DisplayName);

        return new LoginResult(token.Value, token.ExpiresAt, new UserSummary(user.Id, user.DisplayName));
    }
}
