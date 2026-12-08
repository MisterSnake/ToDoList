namespace TaskManager.Application.Users.Login;

/// <summary>
/// A refused login. It deliberately carries no reason: an unknown email and a wrong password must be
/// indistinguishable.
/// </summary>
public sealed class InvalidCredentialsException() : Exception("Invalid email or password");
