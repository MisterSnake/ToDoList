using Bogus;
using TaskManager.Application.Users.Register;

namespace TaskManager.UnitTests.Application.Users;

public class RegisterUserCommandValidatorTests
{
    private readonly RegisterUserCommandValidator _validator = new();

    private static readonly Faker Faker = new();

    private static RegisterUserCommand Valid() =>
        new(Faker.Internet.ExampleEmail(), "Ana", Faker.Internet.Password(16));

    [Fact]
    public void A_valid_command_passes()
    {
        InvalidFields(Valid()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("@example.com")]
    [InlineData("ana@")]
    [InlineData("ana@@example.com")]
    [InlineData("ana smith@example.com")]
    [InlineData("ana@exa mple.com")]
    [InlineData("ana..smith@example.com")]
    [InlineData("ana@-example.com")]
    [InlineData("ana@example.com\nBcc: other@example.com")]
    public void A_missing_or_malformed_email_is_rejected(string? email)
    {
        InvalidFields(Valid() with { Email = email }).ShouldBe(["Email"]);
    }

    [Theory]
    [InlineData(" Ana@Example.COM ")]
    [InlineData("ana.o'neill+tasks@mail.example.co.uk")]
    [InlineData("ana@localhost")]
    public void A_well_formed_email_is_accepted_with_surrounding_spaces_ignored(string email)
    {
        InvalidFields(Valid() with { Email = email }).ShouldBeEmpty();
    }

    [Fact]
    public void An_email_of_254_characters_after_trimming_is_accepted()
    {
        InvalidFields(Valid() with { Email = $"  {EmailOfLength(254)}  " }).ShouldBeEmpty();
    }

    [Fact]
    public void An_email_of_255_characters_is_rejected()
    {
        InvalidFields(Valid() with { Email = EmailOfLength(255) }).ShouldBe(["Email"]);
    }

    [Fact]
    public void A_local_part_over_64_characters_is_rejected()
    {
        InvalidFields(Valid() with { Email = $"{new string('a', 65)}@example.com" }).ShouldBe(["Email"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_display_name_is_rejected(string? displayName)
    {
        InvalidFields(Valid() with { DisplayName = displayName }).ShouldBe(["DisplayName"]);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void The_display_name_is_1_to_100_characters_after_trimming(int length, bool valid)
    {
        var command = Valid() with { DisplayName = $"  {new string('a', length)}  " };

        InvalidFields(command).ShouldBe(valid ? [] : ["DisplayName"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void A_missing_password_is_rejected(string? password)
    {
        InvalidFields(Valid() with { Password = password }).ShouldBe(["Password"]);
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void The_password_is_8_to_128_characters(int length, bool valid)
    {
        var command = Valid() with { Password = new string('a', length) };

        InvalidFields(command).ShouldBe(valid ? [] : ["Password"]);
    }

    // No composition rules and no trimming: spaces count like any other character.
    [Theory]
    [InlineData("abcdefgh")]
    [InlineData(" abcdef ")]
    [InlineData("        ")]
    public void Any_8_characters_are_an_acceptable_password(string password)
    {
        InvalidFields(Valid() with { Password = password }).ShouldBeEmpty();
    }

    [Fact]
    public void Every_invalid_field_is_reported_once()
    {
        var failures = _validator.Validate(new RegisterUserCommand("not-an-email", "", "short")).Errors;

        failures.Select(failure => failure.PropertyName)
            .ShouldBe(["Email", "DisplayName", "Password"], ignoreOrder: true);
    }

    private string[] InvalidFields(RegisterUserCommand command) =>
        _validator.Validate(command).Errors.Select(failure => failure.PropertyName).Distinct().ToArray();

    // Domain labels are limited to 63 characters, so a long address needs several of them.
    private static string EmailOfLength(int length)
    {
        var prefix = $"{new string('a', 64)}@{new string('b', 63)}.{new string('c', 63)}.";
        return prefix + new string('d', length - prefix.Length);
    }
}
