namespace TaskManager.Application.Abstractions.Security;

public interface IAccessTokenIssuer
{
    /// <summary>Returns a signed, short-lived token that identifies the user.</summary>
    AccessToken Issue(Guid userId, string displayName);
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
