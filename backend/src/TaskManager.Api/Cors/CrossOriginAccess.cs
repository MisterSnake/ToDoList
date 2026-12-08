using Microsoft.AspNetCore.Cors.Infrastructure;

namespace TaskManager.Api.Cors;

/// <summary>Which browser origins may read the responses of the API.</summary>
public static class CrossOriginAccess
{
    public const string PolicyName = "frontend";

    private const string AllowedOriginsKey = "Cors:AllowedOrigins";

    /// <summary>
    /// Allows exactly the configured origins, and none when nothing is configured. Tokens travel in the
    /// <c>Authorization</c> header, so cookies are never allowed.
    /// </summary>
    public static IServiceCollection AddCrossOriginAccess(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddCors();
        // Read when the options are first used, so that configuration sources added later are honored.
        services.Configure<CorsOptions>(options => options.AddPolicy(PolicyName, policy => policy
            .WithOrigins(AllowedOrigins(configuration))
            .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Delete)
            .WithHeaders("Authorization", "Content-Type")
            // Not readable across origins by default. It tells how long to wait after a 429.
            .WithExposedHeaders("Retry-After")));

        return services;
    }

    public static WebApplication UseCrossOriginAccess(this WebApplication app)
    {
        app.UseCors(PolicyName);

        return app;
    }

    private static string[] AllowedOrigins(IConfiguration configuration)
    {
        var origins = configuration.GetSection(AllowedOriginsKey).Get<string[]>() ?? [];

        return origins.Contains(CorsConstants.AnyOrigin)
            ? throw new InvalidOperationException($"'{AllowedOriginsKey}' must name each origin; '*' is not allowed.")
            : origins;
    }
}
