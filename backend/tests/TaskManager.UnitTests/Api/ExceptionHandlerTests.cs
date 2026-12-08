using System.Text.Json;
using Bogus;
using FluentValidation.Results;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TaskManager.Api.ErrorHandling;
using TaskManager.Application.Tasks;
using TaskManager.Application.Users.Login;
using ValidationException = FluentValidation.ValidationException;

namespace TaskManager.UnitTests.Api;

public sealed class ExceptionHandlerTests : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection()
        .AddLogging()
        .AddErrorHandling()
        .BuildServiceProvider();

    private readonly RecordingLogger<GlobalExceptionHandler> _logger = new();
    private readonly string _secret = new Faker().Random.AlphaNumeric(20);

    private IProblemDetailsService ProblemDetailsService => _services.GetRequiredService<IProblemDetailsService>();

    [Fact]
    public async Task Validation_handler_returns_400_with_every_message_grouped_by_field()
    {
        var exception = new ValidationException(
        [
            new ValidationFailure("Name", "Name is required."),
            new ValidationFailure("Name", "Name is too short."),
            new ValidationFailure("Address.PostalCode", "Postal code is invalid."),
        ]);

        var (handled, context) = await HandleAsync(new ValidationExceptionHandler(ProblemDetailsService), exception);

        handled.ShouldBeTrue();
        var errors = ReadProblem(context, expectedStatus: 400).GetProperty("errors");
        errors.GetProperty("name").EnumerateArray().Select(message => message.GetString())
            .ShouldBe(["Name is required.", "Name is too short."]);
        errors.GetProperty("address.postalCode")[0].GetString().ShouldBe("Postal code is invalid.");
    }

    [Fact]
    public async Task Bad_request_handler_returns_400_without_the_exception_message()
    {
        var (handled, context) = await HandleAsync(
            new BadHttpRequestExceptionHandler(ProblemDetailsService), new BadHttpRequestException(_secret));

        handled.ShouldBeTrue();
        ReadProblem(context, expectedStatus: 400).GetRawText().ShouldNotContain(_secret);
    }

    [Fact]
    public async Task Bad_request_handler_keeps_the_status_chosen_by_the_server()
    {
        var exception = new BadHttpRequestException("Too large.", StatusCodes.Status413PayloadTooLarge);

        var (_, context) = await HandleAsync(new BadHttpRequestExceptionHandler(ProblemDetailsService), exception);

        ReadProblem(context, expectedStatus: 413);
    }

    [Fact]
    public async Task Invalid_credentials_handler_returns_401_with_a_generic_title()
    {
        var (handled, context) = await HandleAsync(
            new InvalidCredentialsExceptionHandler(ProblemDetailsService), new InvalidCredentialsException());

        handled.ShouldBeTrue();
        var body = ReadProblem(context, expectedStatus: 401);
        body.GetProperty("title").GetString().ShouldBe("Invalid email or password");
        body.TryGetProperty("detail", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Specific_handlers_ignore_other_exceptions()
    {
        var exception = new InvalidOperationException();

        var (validationHandled, _) = await HandleAsync(
            new ValidationExceptionHandler(ProblemDetailsService), exception);
        var (badRequestHandled, _) = await HandleAsync(
            new BadHttpRequestExceptionHandler(ProblemDetailsService), exception);

        var (credentialsHandled, _) = await HandleAsync(
            new InvalidCredentialsExceptionHandler(ProblemDetailsService), exception);

        validationHandled.ShouldBeFalse();
        credentialsHandled.ShouldBeFalse();
        badRequestHandled.ShouldBeFalse();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Global_handler_returns_a_generic_500_without_exception_data_outside_development(string environment)
    {
        var (handled, context) = await HandleAsync(GlobalHandler(environment), new InvalidOperationException(_secret));

        handled.ShouldBeTrue();
        var body = ReadProblem(context, expectedStatus: 500);
        body.GetProperty("title").GetString().ShouldBe("An unexpected error occurred.");
        body.TryGetProperty("detail", out _).ShouldBeFalse();
        body.GetRawText().ShouldNotContain(_secret);
        body.GetRawText().ShouldNotContain(nameof(InvalidOperationException));
    }

    [Fact]
    public async Task Global_handler_includes_the_exception_message_in_development()
    {
        var (_, context) = await HandleAsync(
            GlobalHandler(Environments.Development), new InvalidOperationException(_secret));

        ReadProblem(context, expectedStatus: 500).GetProperty("detail").GetString().ShouldBe(_secret);
    }

    [Fact]
    public async Task Global_handler_logs_the_exception_with_the_trace_id_sent_to_the_client()
    {
        var exception = new InvalidOperationException(_secret);

        var (_, context) = await HandleAsync(GlobalHandler(Environments.Production), exception);

        var traceId = ReadProblem(context, expectedStatus: 500).GetProperty("traceId").GetString()!;
        var entry = _logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Exception.ShouldBeSameAs(exception);
        entry.Message.ShouldContain(traceId);
    }

    [Fact]
    public async Task Problem_details_are_written_even_when_the_client_does_not_accept_json()
    {
        var context = NewContext();
        context.Request.Headers.Accept = "text/html";

        await GlobalHandler(Environments.Production)
            .TryHandleAsync(context, new InvalidOperationException(), TestContext.Current.CancellationToken);

        ReadProblem(context, expectedStatus: 500);
    }

    [Fact]
    public async Task Task_not_found_handler_returns_the_same_404_without_an_id()
    {
        var (handled, context) = await HandleAsync(
            new TaskNotFoundExceptionHandler(ProblemDetailsService), new TaskNotFoundException());

        handled.ShouldBeTrue();
        var body = ReadProblem(context, expectedStatus: 404);
        body.GetProperty("title").GetString().ShouldBe("Task not found");
        body.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["type", "title", "status", "traceId"], ignoreOrder: true);
    }

    [Fact]
    public async Task Task_owner_not_found_handler_returns_401()
    {
        var (handled, context) = await HandleAsync(
            new TaskOwnerNotFoundExceptionHandler(ProblemDetailsService), new TaskOwnerNotFoundException());

        handled.ShouldBeTrue();
        ReadProblem(context, expectedStatus: 401).TryGetProperty("detail", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Task_handlers_ignore_other_exceptions()
    {
        var exception = new InvalidOperationException();

        var (notFoundHandled, _) = await HandleAsync(
            new TaskNotFoundExceptionHandler(ProblemDetailsService), exception);
        var (ownerHandled, _) = await HandleAsync(
            new TaskOwnerNotFoundExceptionHandler(ProblemDetailsService), exception);

        notFoundHandled.ShouldBeFalse();
        ownerHandled.ShouldBeFalse();
    }

    [Fact]
    public void Task_handlers_are_registered_before_the_global_handler()
    {
        // The descriptors, not the instances: creating the global handler would need a host.
        var handlers = new ServiceCollection().AddErrorHandling()
            .Where(service => service.ServiceType == typeof(IExceptionHandler))
            .Select(service => service.ImplementationType)
            .ToList();

        handlers.ShouldContain(typeof(TaskNotFoundExceptionHandler));
        handlers.ShouldContain(typeof(TaskOwnerNotFoundExceptionHandler));
        handlers[^1].ShouldBe(typeof(GlobalExceptionHandler));
    }

    public void Dispose() => _services.Dispose();

    private static JsonElement ReadProblem(HttpContext context, int expectedStatus)
    {
        context.Response.StatusCode.ShouldBe(expectedStatus);
        context.Response.ContentType.ShouldNotBeNull().ShouldStartWith("application/problem+json");

        context.Response.Body.Position = 0;
        using var document = JsonDocument.Parse(context.Response.Body);
        var body = document.RootElement.Clone();
        body.GetProperty("status").GetInt32().ShouldBe(expectedStatus);
        body.GetProperty("type").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        return body;
    }

    private GlobalExceptionHandler GlobalHandler(string environmentName)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        return new GlobalExceptionHandler(ProblemDetailsService, environment, _logger);
    }

    private DefaultHttpContext NewContext()
    {
        var context = new DefaultHttpContext { RequestServices = _services, TraceIdentifier = "trace-123" };
        context.Response.Body = new MemoryStream();
        return context;
    }

    private async Task<(bool Handled, HttpContext Context)> HandleAsync(IExceptionHandler handler, Exception exception)
    {
        var context = NewContext();
        var handled = await handler.TryHandleAsync(context, exception, TestContext.Current.CancellationToken);
        return (handled, context);
    }
}
