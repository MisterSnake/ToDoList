using Microsoft.IdentityModel.Tokens;

namespace TaskManager.Infrastructure.Security;

/// <summary>Settings shared by the code that issues access tokens and the code that validates them.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>The HMAC-SHA256 key, base64 encoded.</summary>
    public string SigningKey { get; set; } = "";

    public string Issuer { get; set; } = "";

    public string Audience { get; set; } = "";

    public SymmetricSecurityKey CreateSecurityKey() => new(Convert.FromBase64String(SigningKey));
}
