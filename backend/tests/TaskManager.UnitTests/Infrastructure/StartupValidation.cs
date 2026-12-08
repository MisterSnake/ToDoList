using System.Runtime.CompilerServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;
using TaskManager.Infrastructure;

namespace TaskManager.UnitTests.Infrastructure;

/// <summary>Runs the validation that the host runs on start, over the real Infrastructure registrations.</summary>
internal static class StartupValidation
{
    public static async Task RunAsync(string environmentName, params (string Key, string? Value)[] settings)
    {
        // Valid values for every required secret, so that each test only breaks the one it overrides.
        var values = new Dictionary<string, string?>
        {
            ["PasswordHashing:Pepper"] = Convert.ToBase64String(new byte[32]),
            ["Jwt:SigningKey"] = Convert.ToBase64String(new byte[32]),
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-audience",
        };

        foreach (var (key, value) in settings)
        {
            values[key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);

        using var provider = new ServiceCollection()
            .AddSingleton(environment)
            .AddInfrastructure(configuration)
            .BuildServiceProvider();

        await provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(TestContext.Current.CancellationToken);
    }

    public static string DevelopmentSettingsPath([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(thisFile)!, "..", "..", "..", "src", "TaskManager.Api", "appsettings.Development.json"));
}
