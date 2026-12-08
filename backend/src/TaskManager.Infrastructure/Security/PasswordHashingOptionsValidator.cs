using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace TaskManager.Infrastructure.Security;

internal sealed class PasswordHashingOptionsValidator(IHostEnvironment environment)
    : IValidateOptions<PasswordHashingOptions>
{
    public ValidateOptionsResult Validate(string? name, PasswordHashingOptions options)
    {
        if (SecretSetting.Check(
                $"{PasswordHashingOptions.SectionName}:{nameof(PasswordHashingOptions.Pepper)}",
                options.Pepper,
                DevelopmentSecrets.PasswordPepper,
                environment) is { } failure)
        {
            return ValidateOptionsResult.Fail(failure);
        }

        // The limits of the Argon2 specification.
        return options is { Iterations: >= 1, Parallelism: >= 1 } && options.MemorySizeKib >= 8L * options.Parallelism
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"The '{PasswordHashingOptions.SectionName}' cost parameters are not valid for Argon2.");
    }
}
