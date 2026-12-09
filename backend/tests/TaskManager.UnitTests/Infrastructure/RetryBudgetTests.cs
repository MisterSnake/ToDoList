using System.Reflection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application.Abstractions.Data;
using TaskManager.Infrastructure;
using TaskManager.Infrastructure.Persistence;

namespace TaskManager.UnitTests.Infrastructure;

/// <summary>
/// A paused serverless database can take a minute or more to resume, so Azure uses a 60-second connect timeout.
/// The platform ingress gives up on a request after 240 seconds, so every retry policy must finish before that,
/// counting each attempt at the full timeout. Keep these settings in step with <c>infra/main.bicep</c>.
/// </summary>
public class RetryBudgetTests
{
    private const int ConnectTimeoutSeconds = 60;
    private static readonly TimeSpan IngressLimit = TimeSpan.FromSeconds(240);
    private const int ConnectionTimeoutErrorNumber = -2;

    [Fact]
    public void Read_side_retries_a_connection_timeout()
    {
        var logic = ReadSideRetryLogic();

        logic.TransientPredicate(CreateSqlException(ConnectionTimeoutErrorNumber)).ShouldBeTrue();
    }

    [Fact]
    public void Read_side_worst_case_stays_below_the_ingress_limit()
    {
        var logic = ReadSideRetryLogic();

        var waits = logic.RetryIntervalEnumerator;
        waits.Reset();
        var totalWait = TimeSpan.Zero;
        for (var retry = 1; retry < logic.NumberOfTries; retry++)
        {
            waits.MoveNext().ShouldBeTrue();
            totalWait += waits.Current;
        }

        var worstCase = TimeSpan.FromSeconds(logic.NumberOfTries * ConnectTimeoutSeconds) + totalWait;

        worstCase.ShouldBeLessThan(IngressLimit);
    }

    [Fact]
    public async Task Write_side_retries_a_connection_timeout()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var strategy = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.CreateExecutionStrategy();

        ShouldRetryOn(strategy, CreateSqlException(ConnectionTimeoutErrorNumber)).ShouldBeTrue();
    }

    [Fact]
    public async Task Write_side_worst_case_stays_below_the_ingress_limit()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var strategy = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.CreateExecutionStrategy();

        var attempts = ReadProperty<int>(strategy, "MaxRetryCount") + 1;
        var maxDelay = ReadProperty<TimeSpan>(strategy, "MaxRetryDelay");
        var worstCase = TimeSpan.FromSeconds(attempts * ConnectTimeoutSeconds) + (attempts - 1) * maxDelay;

        worstCase.ShouldBeLessThan(IngressLimit);
    }

    private static SqlRetryLogicBase ReadSideRetryLogic()
    {
        var factory = new SqlConnectionFactory("Server=db.example.test;Database=sample;User Id=someone");
        using var connection = factory.CreateConnection();
        return connection.RetryLogicProvider.ShouldNotBeNull().RetryLogic;
    }

    private static ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Server=db.example.test;Database=sample;User Id=someone",
            })
            .Build();

        return new ServiceCollection().AddInfrastructure(configuration).BuildServiceProvider(validateScopes: true);
    }

    private static bool ShouldRetryOn(object strategy, Exception exception) =>
        (bool)FindMember(strategy, "ShouldRetryOn", isMethod: true).Invoke(strategy, [exception])!;

    private static T ReadProperty<T>(object strategy, string name) =>
        (T)FindProperty(strategy, name).GetValue(strategy)!;

    private static PropertyInfo FindProperty(object target, string name) =>
        target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"{target.GetType()} has no property {name}.");

    private static MethodInfo FindMember(object target, string name, bool isMethod) =>
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"{target.GetType()} has no method {name}.");

    /// <summary>SqlException has no public constructor, so it is built the way SqlClient does it.</summary>
    private static SqlException CreateSqlException(int number)
    {
        var errorCtor = typeof(SqlError).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)
            .OrderByDescending(constructor => constructor.GetParameters().Length).First();
        var error = errorCtor.Invoke(errorCtor.GetParameters().Select(parameter => parameter.Name switch
        {
            "infoNumber" => number,
            "errorState" => (byte)0,
            "errorClass" => (byte)20,
            "server" => "server",
            "errorMessage" => "error",
            "procedure" => "",
            "lineNumber" => 0,
            _ => parameter.ParameterType.IsValueType
                ? Activator.CreateInstance(parameter.ParameterType)
                : null,
        }).ToArray());

        var errors = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), nonPublic: true)!;
        typeof(SqlErrorCollection).GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(errors, [error]);

        var create = typeof(SqlException).GetMethod(
            "CreateException",
            BindingFlags.Static | BindingFlags.NonPublic,
            [typeof(SqlErrorCollection), typeof(string)])!;
        return (SqlException)create.Invoke(null, [errors, "11.0.0"])!;
    }
}
