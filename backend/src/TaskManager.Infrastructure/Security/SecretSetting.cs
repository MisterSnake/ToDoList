using Microsoft.Extensions.Hosting;

namespace TaskManager.Infrastructure.Security;

/// <summary>The rules that every configured secret must meet.</summary>
internal static class SecretSetting
{
    private const int MinimumLength = 32;

    /// <summary>Returns why the value is not acceptable, or <c>null</c>. The value itself is never included.</summary>
    public static string? Check(string setting, string? value, string developmentValue, IHostEnvironment environment)
    {
        // The binder can assign null despite the declared type, for example for an explicit null in JSON.
        value ??= "";

        if (!Convert.TryFromBase64String(value, new byte[value.Length], out var length) || length < MinimumLength)
        {
            return $"'{setting}' must be set to at least {MinimumLength} bytes of random data, base64 encoded.";
        }

        return !environment.IsDevelopment() && value == developmentValue
            ? $"'{setting}' holds the committed value, which is only allowed in the Development environment."
            : null;
    }
}
