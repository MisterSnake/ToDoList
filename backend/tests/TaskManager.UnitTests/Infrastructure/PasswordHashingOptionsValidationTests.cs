using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TaskManager.Infrastructure.Security;

namespace TaskManager.UnitTests.Infrastructure;

public class PasswordHashingOptionsValidationTests
{
    private const string Setting = "PasswordHashing:Pepper";

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task A_32_byte_pepper_is_accepted(string environment)
    {
        await Should.NotThrowAsync(() => StartupValidation.RunAsync(environment, (Setting, RandomBase64(32))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64 !!")]
    public async Task A_missing_or_unreadable_pepper_fails_startup(string? pepper)
    {
        var exception = await Should.ThrowAsync<OptionsValidationException>(
            () => StartupValidation.RunAsync("Production", (Setting, pepper)));

        exception.Message.ShouldContain(Setting);
    }

    [Fact]
    public async Task A_pepper_shorter_than_32_bytes_fails_startup()
    {
        var exception = await Should.ThrowAsync<OptionsValidationException>(
            () => StartupValidation.RunAsync("Development", (Setting, RandomBase64(31))));

        exception.Message.ShouldContain("32 bytes");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task The_committed_development_pepper_is_refused_outside_development(string environment)
    {
        var exception = await Should.ThrowAsync<OptionsValidationException>(
            () => StartupValidation.RunAsync(environment, (Setting, DevelopmentSecrets.PasswordPepper)));

        exception.Message.ShouldContain("Development");
    }

    [Fact]
    public async Task The_committed_development_pepper_is_accepted_in_development()
    {
        await Should.NotThrowAsync(() => StartupValidation.RunAsync("Development", (Setting, DevelopmentSecrets.PasswordPepper)));
    }

    // The refusal only protects other environments while it matches what is actually committed.
    [Fact]
    public void The_refused_pepper_is_the_one_committed_in_the_development_settings()
    {
        using var settings = JsonDocument.Parse(
            File.ReadAllText(StartupValidation.DevelopmentSettingsPath()),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });

        settings.RootElement.GetProperty("PasswordHashing").GetProperty("Pepper").GetString()
            .ShouldBe(DevelopmentSecrets.PasswordPepper);
    }

    private static string RandomBase64(int bytes) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));
}
