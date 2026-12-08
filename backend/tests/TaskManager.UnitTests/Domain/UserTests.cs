using Bogus;
using TaskManager.Domain.Users;

namespace TaskManager.UnitTests.Domain;

public class UserTests
{
    private readonly Faker _faker = new();

    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Create_generates_a_unique_version_7_id()
    {
        var first = CreateUser();
        var second = CreateUser();

        first.Id.Version.ShouldBe(7);
        second.Id.ShouldNotBe(first.Id);
    }

    [Fact]
    public void Create_stores_the_trimmed_email_in_its_original_case_and_the_normalized_email()
    {
        var user = CreateUser(email: " Ana@Example.COM ");

        user.Email.ShouldBe("Ana@Example.COM");
        user.NormalizedEmail.ShouldBe("ana@example.com");
    }

    [Fact]
    public void Create_stores_the_trimmed_display_name()
    {
        CreateUser(displayName: "  Ana Pérez  ").DisplayName.ShouldBe("Ana Pérez");
    }

    [Fact]
    public void Create_keeps_the_password_hash_and_takes_the_creation_time_from_the_caller()
    {
        var hash = _faker.Random.AlphaNumeric(40);

        var user = User.Create(_faker.Internet.Email(), _faker.Name.FullName(), hash, Now);

        user.PasswordHash.ShouldBe(hash);
        user.CreatedAt.ShouldBe(Now);
    }

    private User CreateUser(string? email = null, string? displayName = null) =>
        User.Create(
            email ?? _faker.Internet.Email(),
            displayName ?? _faker.Name.FullName(),
            _faker.Random.AlphaNumeric(40),
            Now);
}
