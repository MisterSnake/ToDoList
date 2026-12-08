using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace TaskManager.Infrastructure.Security;

internal sealed class JwtOptionsValidator(IHostEnvironment environment) : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        var failures = new List<string>();

        if (SecretSetting.Check(
                $"{JwtOptions.SectionName}:{nameof(JwtOptions.SigningKey)}",
                options.SigningKey,
                DevelopmentSecrets.JwtSigningKey,
                environment) is { } failure)
        {
            failures.Add(failure);
        }

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            failures.Add($"'{JwtOptions.SectionName}:{nameof(JwtOptions.Issuer)}' must be set.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            failures.Add($"'{JwtOptions.SectionName}:{nameof(JwtOptions.Audience)}' must be set.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
