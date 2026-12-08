using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>Hosts the real API in memory against the given database, plus the test-only endpoints.</summary>
public sealed class ApiFactory(
    string connectionString,
    string environment = "Development",
    int authPermitLimit = ApiFactory.UnthrottledPermitLimit)
    : WebApplicationFactory<Program>
{
    // Every in-memory request comes from the same client, so the real limit would throttle ordinary tests.
    private const int UnthrottledPermitLimit = 10_000;

    // Random per run, and shared by all factories so that they can verify each other's password hashes.
    private static readonly string Pepper = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static readonly string SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public TestRequestRecorder Recorder { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("PasswordHashing:Pepper", Pepper);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting(
            "RateLimiting:Auth:PermitLimit", authPermitLimit.ToString(CultureInfo.InvariantCulture));
        builder.ConfigureTestServices(services => services.AddTestEndpoints(Recorder));
    }
}
