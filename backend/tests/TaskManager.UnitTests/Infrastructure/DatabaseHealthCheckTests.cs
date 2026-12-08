using System.Data.Common;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TaskManager.Application.Abstractions.Data;
using TaskManager.Infrastructure.Health;

namespace TaskManager.UnitTests.Infrastructure;

public class DatabaseHealthCheckTests
{
    private readonly IDbConnectionFactory _connectionFactory = Substitute.For<IDbConnectionFactory>();

    [Fact]
    public async Task Successful_query_reports_healthy()
    {
        var connection = new FakeDbConnection();
        _connectionFactory.OpenConnectionAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DbConnection>(connection));

        var result = await CheckAsync();

        result.Status.ShouldBe(HealthStatus.Healthy);
        connection.ExecutedCommands.ShouldBe(["SELECT 1"]);
        connection.WasDisposed.ShouldBeTrue();
    }

    [Fact]
    public async Task Connection_failure_reports_unhealthy_without_passing_the_exception_through()
    {
        _connectionFactory.OpenConnectionAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Host=db.internal;Password=hunter2"));

        var result = await CheckAsync();

        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Exception.ShouldBeNull();
        result.Description.ShouldBeNull();
        result.Data.ShouldBeEmpty();
    }

    [Fact]
    public async Task Query_failure_reports_unhealthy()
    {
        var connection = new FakeDbConnection(new TimeoutException());
        _connectionFactory.OpenConnectionAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DbConnection>(connection));

        var result = await CheckAsync();

        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Exception.ShouldBeNull();
    }

    private Task<HealthCheckResult> CheckAsync() =>
        new DatabaseHealthCheck(_connectionFactory, NullLogger<DatabaseHealthCheck>.Instance)
            .CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);
}
