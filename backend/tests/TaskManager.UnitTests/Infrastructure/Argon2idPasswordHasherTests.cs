using System.Security.Cryptography;
using Bogus;
using Microsoft.Extensions.Options;
using TaskManager.Infrastructure.Security;

namespace TaskManager.UnitTests.Infrastructure;

public class Argon2idPasswordHasherTests
{
    private readonly string _password = new Faker().Internet.Password(16);
    private readonly string _pepper = NewPepper();

    [Fact]
    public void Hash_with_the_default_parameters_produces_an_argon2id_phc_string()
    {
        var hasher = new Argon2idPasswordHasher(Options.Create(new PasswordHashingOptions { Pepper = _pepper }));

        var hash = hasher.Hash(_password);

        var parts = hash.Split('$');
        parts.Length.ShouldBe(6);
        parts[0].ShouldBeEmpty();
        parts[1].ShouldBe("argon2id");
        parts[2].ShouldBe("v=19");
        parts[3].ShouldBe("m=19456,t=2,p=1");
        FromUnpaddedBase64(parts[4]).Length.ShouldBe(16);
        FromUnpaddedBase64(parts[5]).Length.ShouldBe(32);
        hash.ShouldNotContain(_password);
        hasher.Verify(_password, hash).ShouldBeTrue();
    }

    [Fact]
    public void Hashing_the_same_password_twice_gives_different_hashes()
    {
        var hasher = FastHasher();

        hasher.Hash(_password).ShouldNotBe(hasher.Hash(_password));
    }

    [Fact]
    public void Verify_accepts_the_right_password()
    {
        var hasher = FastHasher();

        hasher.Verify(_password, hasher.Hash(_password)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("another-password")]
    public void Verify_rejects_a_wrong_password(string wrongPassword)
    {
        var hasher = FastHasher();

        hasher.Verify(wrongPassword, hasher.Hash(_password)).ShouldBeFalse();
    }

    [Fact]
    public void Hash_refuses_an_empty_password()
    {
        Should.Throw<ArgumentException>(() => FastHasher().Hash(""));
    }

    [Fact]
    public void Verify_does_not_trim_or_change_the_password()
    {
        var hasher = FastHasher();
        var hash = hasher.Hash(_password);

        hasher.Verify($" {_password} ", hash).ShouldBeFalse();
    }

    [Fact]
    public void Verify_fails_with_a_different_pepper()
    {
        var hash = FastHasher().Hash(_password);

        FastHasher(pepper: NewPepper()).Verify(_password, hash).ShouldBeFalse();
    }

    [Fact]
    public void Verify_reads_the_parameters_from_the_hash()
    {
        var hash = FastHasher(memorySizeKib: 64, iterations: 1).Hash(_password);

        FastHasher(memorySizeKib: 128, iterations: 3).Verify(_password, hash).ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a hash")]
    [InlineData("$argon2i$v=19$m=64,t=1,p=1$c2FsdHNhbHRzYWx0c2FsdA$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=x,t=1,p=1$c2FsdHNhbHRzYWx0c2FsdA$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=64,t=1,p=1$***$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=64,t=1,p=1$c2FsdHNhbHRzYWx0c2FsdA$")]
    public void Verify_rejects_a_malformed_hash(string malformed)
    {
        FastHasher().Verify(_password, malformed).ShouldBeFalse();
    }

    [Fact]
    public void Dummy_hash_uses_the_same_parameters_and_never_verifies()
    {
        var hasher = FastHasher();

        hasher.DummyHash.ShouldStartWith("$argon2id$v=19$m=64,t=1,p=1$");
        hasher.DummyHash.ShouldBe(hasher.DummyHash);
        hasher.Verify(_password, hasher.DummyHash).ShouldBeFalse();
    }

    // Reduced cost parameters keep the tests fast.
    private Argon2idPasswordHasher FastHasher(string? pepper = null, int memorySizeKib = 64, int iterations = 1) =>
        new(Options.Create(new PasswordHashingOptions
        {
            Pepper = pepper ?? _pepper,
            MemorySizeKib = memorySizeKib,
            Iterations = iterations,
        }));

    private static string NewPepper() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static byte[] FromUnpaddedBase64(string value) =>
        Convert.FromBase64String(value.PadRight((value.Length + 3) / 4 * 4, '='));
}
