using TaskManager.Domain.Users;

namespace TaskManager.UnitTests.Domain;

public class EmailNormalizerTests
{
    [Theory]
    [InlineData(" Ana@Example.COM ", "ana@example.com")]
    [InlineData("ana@example.com", "ana@example.com")]
    [InlineData("\tANA@EXAMPLE.COM\r\n", "ana@example.com")]
    public void Normalize_trims_and_lowercases(string email, string expected)
    {
        EmailNormalizer.Normalize(email).ShouldBe(expected);
    }
}
