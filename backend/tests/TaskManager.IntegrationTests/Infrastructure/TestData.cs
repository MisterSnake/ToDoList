using Bogus;
using TaskManager.Domain.Users;

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>Data that no other test, or earlier run against the same database, can collide with.</summary>
public static class TestData
{
    public static string UniqueEmail() => $"{new Faker().Random.AlphaNumeric(8)}.{Guid.NewGuid():N}@example.com";

    public static string DisplayName() => new Faker().Name.FullName();

    public static string Password() => new Faker().Internet.Password(16);

    /// <summary>A user for persistence tests, whose password hash is only a placeholder.</summary>
    public static User User(string? email = null) =>
        Domain.Users.User.Create(
            email ?? UniqueEmail(), DisplayName(), $"hash-{Guid.NewGuid():N}", DateTimeOffset.UtcNow);
}
