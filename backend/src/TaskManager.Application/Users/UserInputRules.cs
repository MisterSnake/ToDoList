using System.Text.RegularExpressions;

namespace TaskManager.Application.Users;

/// <summary>The limits of the account fields. The frontend applies the same rules.</summary>
internal static partial class UserInputRules
{
    public const int EmailMaxLength = 254;
    public const int DisplayNameMaxLength = 100;
    public const int PasswordMinLength = 8;

    /// <summary>Also bounds the cost of hashing, so it is checked before any password is hashed or verified.</summary>
    public const int PasswordMaxLength = 128;

    /// <summary>
    /// The pattern of Angular's <c>Validators.email</c> (the HTML definition of an address with a local part of
    /// at most 64 characters), so that client and server accept the same addresses.
    /// </summary>
    [GeneratedRegex(
        @"\A(?=.{1,64}@)[a-zA-Z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[a-zA-Z0-9!#$%&'*+/=?^_`{|}~-]+)*"
        + @"@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*\z",
        RegexOptions.CultureInvariant)]
    public static partial Regex EmailFormat();
}
