using Bogus;
using NSubstitute;
using TaskManager.Application.Abstractions.Security;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Application.Users.Login;

namespace TaskManager.UnitTests.Application.Users;

public class LoginQueryHandlerTests
{
    private const string DummyHash = "dummy-hash";

    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly IUserCredentialsReader _users = Substitute.For<IUserCredentialsReader>();
    private readonly IAccessTokenIssuer _tokens = Substitute.For<IAccessTokenIssuer>();

    private readonly string _email;
    private readonly string _password = new Faker().Internet.Password(16);
    private readonly UserCredentials _stored;
    private readonly AccessToken _token = new("signed-token", new DateTimeOffset(2026, 11, 28, 11, 0, 0, TimeSpan.Zero));

    public LoginQueryHandlerTests()
    {
        var faker = new Faker();
        _email = faker.Internet.ExampleEmail().ToLowerInvariant();
        _stored = new UserCredentials(Guid.CreateVersion7(), faker.Name.FullName(), "stored-hash");
        _hasher.DummyHash.Returns(DummyHash);
        _tokens.Issue(_stored.Id, _stored.DisplayName).Returns(_token);
    }

    [Fact]
    public async Task The_email_is_normalized_before_the_lookup()
    {
        GivenTheAccountExists();
        GivenThePasswordMatches();

        await HandleAsync($" {_email.ToUpperInvariant()} ");

        await _users.Received(1).FindByEmailAsync(_email, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_right_password_returns_the_token_and_the_user()
    {
        GivenTheAccountExists();
        GivenThePasswordMatches();

        var result = await HandleAsync(_email);

        result.ShouldBe(new LoginResult(
            _token.Value, _token.ExpiresAt, new UserSummary(_stored.Id, _stored.DisplayName)));
    }

    [Fact]
    public async Task A_wrong_password_throws_invalid_credentials_and_issues_no_token()
    {
        GivenTheAccountExists();

        await Should.ThrowAsync<InvalidCredentialsException>(() => HandleAsync(_email));

        _hasher.Received(1).Verify(_password, _stored.PasswordHash);
        _tokens.DidNotReceiveWithAnyArgs().Issue(default, default!);
    }

    // The same work as for a wrong password, so that response time does not reveal that no account exists.
    [Fact]
    public async Task An_unknown_email_verifies_against_the_dummy_hash_then_throws_invalid_credentials()
    {
        await Should.ThrowAsync<InvalidCredentialsException>(() => HandleAsync(_email));

        _hasher.Received(1).Verify(_password, DummyHash);
        _hasher.ReceivedWithAnyArgs(1).Verify(default!, default!);
        _tokens.DidNotReceiveWithAnyArgs().Issue(default, default!);
    }

    [Fact]
    public async Task An_unknown_email_is_refused_even_if_the_dummy_verification_succeeded()
    {
        _hasher.Verify(_password, DummyHash).Returns(true);

        await Should.ThrowAsync<InvalidCredentialsException>(() => HandleAsync(_email));
    }

    private void GivenTheAccountExists() =>
        _users.FindByEmailAsync(_email, Arg.Any<CancellationToken>()).Returns(_stored);

    private void GivenThePasswordMatches() => _hasher.Verify(_password, _stored.PasswordHash).Returns(true);

    private Task<LoginResult> HandleAsync(string email) =>
        new LoginQueryHandler(_users, _hasher, _tokens)
            .Handle(new LoginQuery(email, _password), TestContext.Current.CancellationToken);
}
