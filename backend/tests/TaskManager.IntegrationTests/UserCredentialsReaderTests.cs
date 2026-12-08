using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Domain.Users;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public class UserCredentialsReaderTests(SqlServerContainerFixture sqlServer)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FindByEmailAsync_returns_the_id_display_name_and_hash()
    {
        await using var provider = InfrastructureServices.Build(sqlServer.ConnectionString);
        var user = await AddUserAsync(provider);

        var credentials = await Reader(provider).FindByEmailAsync(user.NormalizedEmail, CancellationToken);

        credentials.ShouldBe(new UserCredentials(user.Id, user.DisplayName, user.PasswordHash));
    }

    [Fact]
    public async Task FindByEmailAsync_returns_null_for_an_unknown_email()
    {
        await using var provider = InfrastructureServices.Build(sqlServer.ConnectionString);

        var credentials = await Reader(provider).FindByEmailAsync(TestData.UniqueEmail(), CancellationToken);

        credentials.ShouldBeNull();
    }

    [Fact]
    public async Task FindByEmailAsync_treats_the_email_as_data_not_sql()
    {
        await using var provider = InfrastructureServices.Build(sqlServer.ConnectionString);
        await AddUserAsync(provider);

        var credentials = await Reader(provider).FindByEmailAsync("' OR 1=1 --", CancellationToken);

        credentials.ShouldBeNull();
    }

    [Fact]
    public async Task FindByIdAsync_returns_the_id_and_display_name()
    {
        await using var provider = InfrastructureServices.Build(sqlServer.ConnectionString);
        var user = await AddUserAsync(provider);

        var summary = await Reader(provider).FindByIdAsync(user.Id, CancellationToken);

        summary.ShouldBe(new UserSummary(user.Id, user.DisplayName));
    }

    [Fact]
    public async Task FindByIdAsync_returns_null_for_an_unknown_id()
    {
        await using var provider = InfrastructureServices.Build(sqlServer.ConnectionString);

        (await Reader(provider).FindByIdAsync(Guid.CreateVersion7(), CancellationToken)).ShouldBeNull();
    }

    private static IUserCredentialsReader Reader(ServiceProvider provider) =>
        provider.GetRequiredService<IUserCredentialsReader>();

    private static async Task<User> AddUserAsync(ServiceProvider provider)
    {
        var user = TestData.User();
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IUserRepository>().TryAddAsync(user, CancellationToken);

        return user;
    }
}
