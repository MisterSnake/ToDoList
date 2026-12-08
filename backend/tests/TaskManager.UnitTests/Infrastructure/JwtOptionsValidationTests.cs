using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TaskManager.Infrastructure.Security;

namespace TaskManager.UnitTests.Infrastructure;

public class JwtOptionsValidationTests
{
    private const string Setting = "Jwt:SigningKey";

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task A_32_byte_signing_key_is_accepted(string environment)
    {
        await Should.NotThrowAsync(() => StartupValidation.RunAsync(environment, (Setting, RandomBase64(32))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64 !!")]
    public async Task A_missing_or_unreadable_signing_key_fails_startup(string? key)
    {
        var exception = await Should.ThrowAsync<OptionsValidationException>(
            () => StartupValidation.RunAsync("Production", (Setting, key)));

        exception.Message.ShouldContain(Setting);
    }

    [Fact]
    public async Task A_signing_key_shorter_than_32_bytes_fails_startup()
    {
        var exception = await Should.ThrowAsync<OptionsValidationException>(
            () => StartupValidation.RunAsync("Development", (Setting, RandomBase64(31))));

        exception.Message.ShouldContain("32 bytes");
    }

    [Theory]
    [InlineData("Jwt:Issuer")]
    [InlineData("Jwt:Audience")]
    public async Task A_missing_issuer_or_audience_fails_startup(string setting)
    {
        var exception = await Should.ThrowAsync<OptionsValidationException>(
            () => StartupValidation.RunAsync("Production", (setting, "")));

        exception.Message.ShouldContain(setting);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task The_committed_development_key_is_refused_outside_development(string environment)
    {
        var exception = await Should.ThrowAsync<OptionsValidationException>(
            () => StartupValidation.RunAsync(environment, (Setting, DevelopmentSecrets.JwtSigningKey)));

        exception.Message.ShouldContain("Development");
    }

    [Fact]
    public async Task The_committed_development_key_is_accepted_in_development()
    {
        await Should.NotThrowAsync(
            () => StartupValidation.RunAsync("Development", (Setting, DevelopmentSecrets.JwtSigningKey)));
    }

    [Fact]
    public void The_refused_key_is_the_one_committed_in_the_development_settings()
    {
        using var settings = JsonDocument.Parse(
            File.ReadAllText(StartupValidation.DevelopmentSettingsPath()),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });

        settings.RootElement.GetProperty("Jwt").GetProperty("SigningKey").GetString()
            .ShouldBe(DevelopmentSecrets.JwtSigningKey);
    }

    private static string RandomBase64(int bytes) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));
}
