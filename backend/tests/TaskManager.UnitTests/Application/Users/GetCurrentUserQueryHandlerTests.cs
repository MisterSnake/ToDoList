using Bogus;
using NSubstitute;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Application.Users.GetCurrent;

namespace TaskManager.UnitTests.Application.Users;

public class GetCurrentUserQueryHandlerTests
{
    private readonly IUserCredentialsReader _users = Substitute.For<IUserCredentialsReader>();

    [Fact]
    public async Task An_existing_user_is_returned_with_id_and_display_name()
    {
        var user = new UserSummary(Guid.CreateVersion7(), new Faker().Name.FullName());
        _users.FindByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        (await HandleAsync(user.Id)).ShouldBe(user);
    }

    [Fact]
    public async Task A_missing_user_is_reported_as_null()
    {
        (await HandleAsync(Guid.CreateVersion7())).ShouldBeNull();
    }

    private Task<UserSummary?> HandleAsync(Guid userId) =>
        new GetCurrentUserQueryHandler(_users)
            .Handle(new GetCurrentUserQuery(userId), TestContext.Current.CancellationToken);
}
