namespace TaskManager.Infrastructure.Security;

/// <summary>
/// The secrets committed in <c>appsettings.Development.json</c>. They are public, so startup refuses them in
/// every other environment.
/// </summary>
public static class DevelopmentSecrets
{
    public const string JwtSigningKey = "ZGV2LW9ubHktc2lnbmluZy1rZXktLW5ldmVyLXVzZS1pbi1wcm9kdWN0aW9u";

    public const string PasswordPepper = "ZGV2LW9ubHktcGVwcGVyLS1uZXZlci11c2UtaW4tcHJvZHVjdGlvbg==";
}
