using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using Microsoft.Extensions.Options;
using TaskManager.Application.Abstractions.Security;

namespace TaskManager.Infrastructure.Security;

/// <summary>
/// Argon2id with a random salt per hash and the pepper passed as the algorithm's secret input. Hashes are PHC
/// strings: <c>$argon2id$v=19$m=…,t=…,p=…$salt$hash</c>.
/// </summary>
public sealed class Argon2idPasswordHasher : IPasswordHasher
{
    private const string Algorithm = "argon2id";
    private const string Version = "v=19";
    private const int SaltLength = 16;
    private const int HashLength = 32;

    private readonly PasswordHashingOptions _options;
    private readonly byte[] _pepper;

    public Argon2idPasswordHasher(IOptions<PasswordHashingOptions> options)
    {
        _options = options.Value;
        _pepper = Convert.FromBase64String(_options.Pepper);
        DummyHash = Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    }

    public string DummyHash { get; }

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        var parameters = new Parameters(_options.MemorySizeKib, _options.Iterations, _options.Parallelism);
        var salt = RandomNumberGenerator.GetBytes(SaltLength);
        var hash = Compute(password, salt, parameters, HashLength);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"${Algorithm}${Version}$m={parameters.MemorySizeKib},t={parameters.Iterations},p={parameters.Parallelism}${Encode(salt)}${Encode(hash)}");
    }

    public bool Verify(string password, string hash)
    {
        // The cost parameters come from the stored hash, not from the current options.
        // Argon2 does not accept an empty password, and no account can have one.
        if (password.Length == 0
            || hash.Split('$') is not ["", Algorithm, Version, var costs, var encodedSalt, var encodedHash]
            || !TryParseParameters(costs, out var parameters)
            || !TryDecode(encodedSalt, out var salt)
            || !TryDecode(encodedHash, out var expected))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Compute(password, salt, parameters, expected.Length),
            expected);
    }

    private byte[] Compute(string password, byte[] salt, Parameters parameters, int length)
    {
        using var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            KnownSecret = _pepper,
            MemorySize = parameters.MemorySizeKib,
            Iterations = parameters.Iterations,
            DegreeOfParallelism = parameters.Parallelism,
        };

        return argon2.GetBytes(length);
    }

    private static bool TryParseParameters(string value, out Parameters parameters)
    {
        parameters = default;

        if (value.Split(',') is not [var memory, var iterations, var parallelism]
            || !TryParseCost(memory, "m=", out var m)
            || !TryParseCost(iterations, "t=", out var t)
            || !TryParseCost(parallelism, "p=", out var p))
        {
            return false;
        }

        parameters = new Parameters(m, t, p);
        return true;
    }

    private static bool TryParseCost(string value, string prefix, out int cost)
    {
        cost = 0;

        return value.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(value.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out cost)
            && cost > 0;
    }

    // PHC strings use base64 without padding.
    private static string Encode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=');

    private static bool TryDecode(string value, out byte[] decoded)
    {
        var padded = value.PadRight((value.Length + 3) / 4 * 4, '=');
        var buffer = new byte[padded.Length];

        if (value.Length == 0 || !Convert.TryFromBase64String(padded, buffer, out var written))
        {
            decoded = [];
            return false;
        }

        decoded = buffer[..written];
        return true;
    }

    private readonly record struct Parameters(int MemorySizeKib, int Iterations, int Parallelism);
}
