using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.SqlClient;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Domain.Users;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public class UserRepositoryTests(SqlServerContainerFixture sqlServer)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private sealed record Row(Guid Id, string Email, string DisplayName, string PasswordHash);

    [Fact]
    public async Task TryAddAsync_saves_a_new_user_and_returns_true()
    {
        await using var provider = InfrastructureServices.Build(sqlServer.ConnectionString);
        var user = TestData.User();

        var added = await TryAddAsync(provider, user);

        added.ShouldBeTrue();
        (await RowsAsync(user.NormalizedEmail))
            .ShouldBe([new Row(user.Id, user.Email, user.DisplayName, user.PasswordHash)]);
    }

    [Fact]
    public async Task TryAddAsync_returns_false_and_saves_nothing_for_a_duplicate_normalized_email()
    {
        await using var provider = InfrastructureServices.Build(sqlServer.ConnectionString);
        var original = TestData.User();
        await TryAddAsync(provider, original);
        var duplicate = TestData.User($"  {original.Email.ToUpperInvariant()} ");

        var added = await TryAddAsync(provider, duplicate);

        added.ShouldBeFalse();
        (await RowsAsync(original.NormalizedEmail))
            .ShouldBe([new Row(original.Id, original.Email, original.DisplayName, original.PasswordHash)]);
    }

    [Fact]
    public async Task TryAddAsync_leaves_the_context_usable_after_a_duplicate()
    {
        await using var provider = InfrastructureServices.Build(sqlServer.ConnectionString);
        var original = TestData.User();
        await TryAddAsync(provider, original);
        await using var scope = provider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        await repository.TryAddAsync(TestData.User(original.Email), CancellationToken);

        var added = await repository.TryAddAsync(TestData.User(), CancellationToken);

        added.ShouldBeTrue();
    }

    [Fact]
    public async Task Concurrent_inserts_of_the_same_email_leave_exactly_one_row()
    {
        await using var provider = InfrastructureServices.Build(sqlServer.ConnectionString);
        var email = TestData.UniqueEmail();
        var users = Enumerable.Range(0, 8).Select(_ => TestData.User(email)).ToArray();

        var results = await Task.WhenAll(users.Select(user => Task.Run(() => TryAddAsync(provider, user))));

        results.Count(added => added).ShouldBe(1);
        (await RowsAsync(email.ToLowerInvariant())).ShouldHaveSingleItem();
    }

    private static async Task<bool> TryAddAsync(ServiceProvider provider, User user)
    {
        await using var scope = provider.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<IUserRepository>()
            .TryAddAsync(user, CancellationToken);
    }

    private async Task<Row[]> RowsAsync(string normalizedEmail)
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);
        var rows = await connection.QueryAsync<(Guid, string, string, string)>(new CommandDefinition(
            "SELECT id, email, display_name, password_hash FROM users WHERE normalized_email = @normalizedEmail",
            new { normalizedEmail },
            cancellationToken: CancellationToken));

        return rows.Select(row => new Row(row.Item1, row.Item2, row.Item3, row.Item4)).ToArray();
    }
}
