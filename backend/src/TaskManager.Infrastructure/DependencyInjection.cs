using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TaskManager.Application.Abstractions.Data;
using TaskManager.Application.Abstractions.Security;
using TaskManager.Application.Abstractions.Tasks;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Infrastructure.Health;
using TaskManager.Infrastructure.Persistence;
using TaskManager.Infrastructure.Persistence.Tasks;
using TaskManager.Infrastructure.Persistence.Users;
using TaskManager.Infrastructure.Security;

namespace TaskManager.Infrastructure;

public static class DependencyInjection
{
    private const string ConnectionStringName = "Default";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // The connection string is read when a context or the factory is first resolved, so that configuration
        // sources added later (environment, tests) are honored.
        services.AddDbContext<AppDbContext>((_, options) => options
            .UseSqlServer(ConnectionString(configuration), sqlServer => sqlServer.EnableRetryOnFailure(
                maxRetryCount: 2,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                // A connection timeout while a paused database resumes. See RetryBudgetTests.
                errorNumbersToAdd: [SqlConnectionFactory.ConnectionTimeoutErrorNumber]))
            // EF Core logs a failed write as an error before the caller can handle it, which would report every
            // registration of an existing email as a failure. A failure that nothing handles is still logged as
            // an error by whoever catches the exception.
            .ConfigureWarnings(warnings => warnings.Log(
                (RelationalEventId.CommandError, LogLevel.Debug),
                (CoreEventId.SaveChangesFailed, LogLevel.Debug))));

        services.AddSingleton<IDbConnectionFactory>(_ => new SqlConnectionFactory(ConnectionString(configuration)));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<IUserCredentialsReader, UserCredentialsReader>();
        services.AddScoped<ITaskRepository, TaskRepository>();
        services.AddSingleton<ITaskReader, TaskReader>();

        // Registration is process-wide, and repeating it only replaces the handler.
        SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());

        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

        AddSecurity(services, configuration);

        return services;
    }

    private static string ConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString(ConnectionStringName) is { Length: > 0 } connectionString
            ? connectionString
            : throw new InvalidOperationException(
                $"The connection string 'ConnectionStrings:{ConnectionStringName}' is not configured.");

    private static void AddSecurity(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<PasswordHashingOptions>, PasswordHashingOptionsValidator>();
        services.AddOptions<PasswordHashingOptions>()
            .Bind(configuration.GetSection(PasswordHashingOptions.SectionName))
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        // A singleton: the dummy hash is computed once.
        services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();
    }
}
