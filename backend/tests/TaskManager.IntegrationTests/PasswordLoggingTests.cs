using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public class PasswordLoggingTests(SqlServerContainerFixture sqlServer)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Registration_and_login_requests_never_log_the_password(string environment)
    {
        var logs = new RecordingLoggerProvider();
        await using var baseFactory = new ApiFactory(sqlServer.ConnectionString, environment);
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder
            // Every level of every category, far more than the shipped configuration writes.
            .ConfigureLogging(logging => logging.AddFilter<RecordingLoggerProvider>(null, LogLevel.Trace))
            .ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(logs)));
        using var client = factory.CreateClient();
        var email = TestData.UniqueEmail();
        // A marker that nothing else would produce.
        var password = $"Pw-{Guid.NewGuid():N}";
        var wrongPassword = $"Wrong-{Guid.NewGuid():N}";

        await client.RegisterAsync(email, "Ana", password);
        await client.RegisterAsync(email, "Ana", password);
        await client.RegisterAsync("not-an-email", "", password);
        await client.LoginAsync(email, password);
        await client.LoginAsync(email, wrongPassword);
        await client.LoginAsync("", password);
        using var malformed = new StringContent($$"""{"password":"{{password}}" """, Encoding.UTF8, "application/json");
        await client.PostAsync(AuthApi.LoginRoute, malformed, CancellationToken);

        logs.Entries.ShouldContain(entry => entry.Level <= LogLevel.Debug, "all levels should be captured");
        var leaks = logs.Entries
            .Select(entry => $"{entry.Message}\n{entry.Exception}")
            .Where(text => text.Contains(password) || text.Contains(wrongPassword));
        leaks.ShouldBeEmpty();
    }
}
