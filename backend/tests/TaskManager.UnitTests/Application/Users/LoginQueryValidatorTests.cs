using TaskManager.Application.Users.Login;

namespace TaskManager.UnitTests.Application.Users;

public class LoginQueryValidatorTests
{
    private readonly LoginQueryValidator _validator = new();

    private static LoginQuery Valid() => new("ana@example.com", "a-password");

    [Fact]
    public void A_valid_query_passes()
    {
        InvalidFields(Valid()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Both_fields_are_required(string? missing)
    {
        InvalidFields(new LoginQuery(missing, missing)).ShouldBe(["Email", "Password"]);
    }

    // The format and the minimum length are registration rules: a login only has to match an account.
    [Fact]
    public void The_email_format_and_the_password_minimum_length_are_not_checked()
    {
        InvalidFields(new LoginQuery("ana", "x")).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(254, true)]
    [InlineData(255, false)]
    public void The_email_is_at_most_254_characters_after_trimming(int length, bool valid)
    {
        var query = Valid() with { Email = $"  {new string('a', length)}  " };

        InvalidFields(query).ShouldBe(valid ? [] : ["Email"]);
    }

    [Theory]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void The_password_is_at_most_128_characters(int length, bool valid)
    {
        var query = Valid() with { Password = new string('a', length) };

        InvalidFields(query).ShouldBe(valid ? [] : ["Password"]);
    }

    private string[] InvalidFields(LoginQuery query) =>
        _validator.Validate(query).Errors.Select(failure => failure.PropertyName).ToArray();
}
