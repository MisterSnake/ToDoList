using Bogus;
using NSubstitute;
using TaskManager.Application.Abstractions.Security;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Application.Users.Register;
using TaskManager.Domain.Users;
using TaskManager.UnitTests.Api;

namespace TaskManager.UnitTests.Application.Users;

public class RegisterUserCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly RecordingLogger<RegisterUserCommandHandler> _logger = new();
    private readonly RegisterUserCommand _command;
    private readonly string _hash = new Faker().Random.AlphaNumeric(40);

    public RegisterUserCommandHandlerTests()
    {
        var faker = new Faker();
        _command = new RegisterUserCommand(
            $" {faker.Internet.ExampleEmail().ToUpperInvariant()} ", faker.Name.FullName(), faker.Internet.Password(16));
        _hasher.Hash(_command.Password!).Returns(_hash);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_password_is_always_hashed_before_the_insert_is_attempted(bool added)
    {
        _users.TryAddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>()).Returns(added);

        await HandleAsync();

        Received.InOrder(() =>
        {
            _hasher.Hash(_command.Password!);
            _users.TryAddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
        });
        _hasher.Received(1).Hash(Arg.Any<string>());
    }

    [Fact]
    public async Task The_user_is_built_from_the_input_the_hash_and_the_current_time()
    {
        User? saved = null;
        await _users.TryAddAsync(Arg.Do<User>(user => saved = user), Arg.Any<CancellationToken>());

        await HandleAsync();

        saved.ShouldNotBeNull();
        saved.Email.ShouldBe(_command.Email!.Trim());
        saved.NormalizedEmail.ShouldBe(EmailNormalizer.Normalize(_command.Email));
        saved.DisplayName.ShouldBe(_command.DisplayName!.Trim());
        saved.PasswordHash.ShouldBe(_hash);
        saved.CreatedAt.ShouldBe(Now);
    }

    [Fact]
    public async Task An_existing_email_completes_normally()
    {
        _users.TryAddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>()).Returns(false);

        await Should.NotThrowAsync(HandleAsync);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Neither_the_password_nor_the_email_is_logged(bool added)
    {
        _users.TryAddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>()).Returns(added);

        await HandleAsync();

        _logger.Entries.ShouldNotBeEmpty();
        foreach (var entry in _logger.Entries)
        {
            entry.Message.ShouldNotContain(_command.Password!, Case.Insensitive);
            entry.Message.ShouldNotContain(_command.Email!.Trim(), Case.Insensitive);
            entry.Message.ShouldNotContain(_hash);
            entry.Exception.ShouldBeNull();
        }
    }

    private Task HandleAsync() =>
        new RegisterUserCommandHandler(_hasher, _users, new FixedTimeProvider(Now), _logger)
            .Handle(_command, TestContext.Current.CancellationToken);
}
