namespace TaskManager.Application.Abstractions.Security;

/// <summary>The single password hashing mechanism, used to register and log in accounts.</summary>
public interface IPasswordHasher
{
    /// <summary>
    /// A hash that no password matches, with the current cost parameters. Verifying against it when an account
    /// does not exist costs the same as verifying a real one.
    /// </summary>
    string DummyHash { get; }

    /// <summary>Returns a self-describing hash with a new random salt.</summary>
    string Hash(string password);

    bool Verify(string password, string hash);
}
