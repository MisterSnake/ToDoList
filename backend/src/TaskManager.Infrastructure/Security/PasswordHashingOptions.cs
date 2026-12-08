namespace TaskManager.Infrastructure.Security;

/// <summary>
/// Argon2id settings. The cost defaults are the OWASP minimum. Stored hashes carry their own parameters, so the
/// costs can be raised without invalidating existing accounts.
/// </summary>
public sealed class PasswordHashingOptions
{
    public const string SectionName = "PasswordHashing";

    /// <summary>
    /// Server-side secret, base64 encoded, never stored in the database. Changing or losing it invalidates
    /// every stored password hash.
    /// </summary>
    public string Pepper { get; set; } = "";

    public int MemorySizeKib { get; set; } = 19 * 1024;

    public int Iterations { get; set; } = 2;

    public int Parallelism { get; set; } = 1;
}
